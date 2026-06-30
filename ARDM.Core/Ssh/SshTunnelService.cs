using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using ARDM.Core.Models;
using Renci.SshNet;
using StackExchange.Redis;

namespace ARDM.Core.Ssh
{
    public class SshTunnelContext : IDisposable
    {
        public SshClient Client { get; set; }
        public ForwardedPortLocal Port { get; set; }
        public int LocalPort { get; set; }

        public void Dispose()
        {
            try { Port?.Stop(); Port?.Dispose(); } catch { }
            try { Client?.Disconnect(); Client?.Dispose(); } catch { }
        }
    }

    public static class SshHelper
    {
        public static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        public static SshClient CreateClient(SshSettings ssh)
        {
            ConnectionInfo info;
            if (!string.IsNullOrEmpty(ssh.PrivateKeyPath) && File.Exists(ssh.PrivateKeyPath))
            {
                var keyFile = string.IsNullOrEmpty(ssh.Passphrase)
                    ? new PrivateKeyFile(ssh.PrivateKeyPath)
                    : new PrivateKeyFile(ssh.PrivateKeyPath, ssh.Passphrase);
                info = new ConnectionInfo(ssh.Host, ssh.Port, ssh.Username,
                    new PrivateKeyAuthenticationMethod(ssh.Username, keyFile));
            }
            else
            {
                info = new ConnectionInfo(ssh.Host, ssh.Port, ssh.Username,
                    new PasswordAuthenticationMethod(ssh.Username, ssh.Password ?? string.Empty));
            }
            info.Timeout = TimeSpan.FromSeconds(ssh.TimeoutSeconds);
            return new SshClient(info);
        }

        public static SshTunnelContext CreateTunnel(SshSettings ssh, string remoteHost, int remotePort)
        {
            var client = CreateClient(ssh);
            client.Connect();
            var localPort = GetFreePort();
            var port = new ForwardedPortLocal("127.0.0.1", (uint)localPort, remoteHost, (uint)remotePort);
            client.AddForwardedPort(port);
            port.Start();
            return new SshTunnelContext { Client = client, Port = port, LocalPort = localPort };
        }
    }

    public static class SshStandaloneTunnelBuilder
    {
        public static ConfigurationOptions Build(ConnectionModel model, List<SshTunnelContext> tunnels)
        {
            var tunnel = SshHelper.CreateTunnel(model.Ssh, model.Host, model.Port);
            tunnels.Add(tunnel);

            var options = new ConfigurationOptions
            {
                AbortOnConnectFail = false,
                AllowAdmin = true,
                ConnectTimeout = 10000
            };
            options.EndPoints.Add("127.0.0.1", tunnel.LocalPort);
            options.DefaultDatabase = model.Database;
            ApplyAuth(options, model);
            return options;
        }

        internal static void ApplyAuth(ConfigurationOptions options, ConnectionModel model)
        {
            if (!string.IsNullOrEmpty(model.Password)) options.Password = model.Password;
            if (!string.IsNullOrEmpty(model.Username)) options.User = model.Username;
            if (model.Tls?.Enabled == true)
            {
                options.Ssl = true;
                if (!string.IsNullOrEmpty(model.Tls.ServerName)) options.SslHost = model.Tls.ServerName;
            }
        }
    }

    public static class SshClusterTunnelBuilder
    {
        public static async Task<ConfigurationOptions> BuildAsync(ConnectionModel model, List<SshTunnelContext> tunnels)
        {
            var initial = SshHelper.CreateTunnel(model.Ssh, model.Host, model.Port);
            tunnels.Add(initial);

            var tempOptions = ConfigurationOptions.Parse($"127.0.0.1:{initial.LocalPort}");
            tempOptions.AbortOnConnectFail = false;
            tempOptions.AllowAdmin = true;
            SshStandaloneTunnelBuilder.ApplyAuth(tempOptions, model);

            using (var mux = await ConnectionMultiplexer.ConnectAsync(tempOptions).ConfigureAwait(false))
            {
                var server = mux.GetServer(mux.GetEndPoints().First());
                var clusterConfig = server.ClusterNodes();
                var options = new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    AllowAdmin = true
                };

                foreach (var node in clusterConfig.Nodes)
                {
                    if (!node.IsConnected || node.IsReplica) continue;
                    var endpoint = node.EndPoint;
                    string remoteHost;
                    int remotePort;
                    if (endpoint is IPEndPoint ip)
                    {
                        remoteHost = ip.Address.ToString();
                        remotePort = ip.Port;
                    }
                    else if (endpoint is DnsEndPoint dns)
                    {
                        remoteHost = dns.Host;
                        remotePort = dns.Port;
                    }
                    else continue;

                    var tunnel = SshHelper.CreateTunnel(model.Ssh, remoteHost, remotePort);
                    tunnels.Add(tunnel);
                    options.EndPoints.Add("127.0.0.1", tunnel.LocalPort);
                }

                SshStandaloneTunnelBuilder.ApplyAuth(options, model);
                return options;
            }
        }
    }

    public static class SshSentinelTunnelBuilder
    {
        public static async Task<ConfigurationOptions> BuildAsync(ConnectionModel model, List<SshTunnelContext> tunnels)
        {
            var sentinelHost = model.SentinelNodes?.FirstOrDefault()?.Split(':') ?? new[] { model.Host, "26379" };
            var sentinelPort = sentinelHost.Length > 1 ? int.Parse(sentinelHost[1]) : 26379;
            var sentinelAddress = sentinelHost[0];

            var sentinelTunnel = SshHelper.CreateTunnel(model.Ssh, sentinelAddress, sentinelPort);
            tunnels.Add(sentinelTunnel);

            var tempOptions = new ConfigurationOptions
            {
                AbortOnConnectFail = false,
                CommandMap = CommandMap.Sentinel,
                ServiceName = model.SentinelMasterName,
                TieBreaker = ""
            };
            tempOptions.EndPoints.Add("127.0.0.1", sentinelTunnel.LocalPort);
            SshStandaloneTunnelBuilder.ApplyAuth(tempOptions, model);

            using (var mux = await ConnectionMultiplexer.ConnectAsync(tempOptions).ConfigureAwait(false))
            {
                var masterEndpoint = mux.GetEndPoints().FirstOrDefault();
                if (masterEndpoint == null)
                    throw new InvalidOperationException("Unable to resolve sentinel master.");

                var masterServer = mux.GetServer(masterEndpoint);
                var masterHost = masterServer.EndPoint.ToString()?.Split(':');
                var masterAddress = masterHost?[0] ?? model.Host;
                var masterPort = masterHost?.Length > 1 ? int.Parse(masterHost[1]) : model.Port;

                var masterTunnel = SshHelper.CreateTunnel(model.Ssh, masterAddress, masterPort);
                tunnels.Add(masterTunnel);

                var options = new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    AllowAdmin = true
                };
                options.EndPoints.Add("127.0.0.1", masterTunnel.LocalPort);
                options.DefaultDatabase = model.Database;
                SshStandaloneTunnelBuilder.ApplyAuth(options, model);
                return options;
            }
        }
    }
}
