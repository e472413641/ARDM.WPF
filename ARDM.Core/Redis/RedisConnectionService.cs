using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ARDM.Core.Models;
using ARDM.Core.Ssh;
using Renci.SshNet;
using StackExchange.Redis;

namespace ARDM.Core.Redis
{
    public class ReadonlyException : Exception
    {
        public ReadonlyException(string command) : base($"Write command blocked in readonly mode: {command}") { }
    }

    public static class ReadonlyCommandGuard
    {
        private static readonly HashSet<string> WriteCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SET", "SETEX", "SETNX", "MSET", "DEL", "UNLINK", "EXPIRE", "PEXPIRE", "EXPIREAT", "PERSIST",
            "RENAME", "RENAMENX", "MOVE", "FLUSHDB", "FLUSHALL", "HSET", "HMSET", "HDEL", "HINCRBY", "HINCRBYFLOAT",
            "LPUSH", "RPUSH", "LPUSHX", "RPUSHX", "LSET", "LREM", "LINSERT", "LTRIM", "RPOPLPUSH",
            "SADD", "SREM", "SMOVE", "SPOP", "ZADD", "ZREM", "ZINCRBY", "XADD", "XDEL", "XTRIM",
            "JSON.SET", "JSON.DEL", "JSON.MSET", "RESTORE", "RESTORE-ASKING", "APPEND", "INCR", "DECR",
            "INCRBY", "DECRBY", "INCRBYFLOAT", "GETSET", "BITOP", "PFADD", "PFMERGE"
        };

        public static void EnsureAllowed(string command, bool readonlyMode)
        {
            if (!readonlyMode || string.IsNullOrWhiteSpace(command)) return;
            var first = command.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (first != null && WriteCommands.Contains(first.ToUpperInvariant()))
                throw new ReadonlyException(first);
        }
    }

    public class RedisSession : IDisposable
    {
        private readonly ConnectionModel _model;
        private readonly CommandLogService _commandLog;
        private readonly List<SshTunnelContext> _tunnels = new List<SshTunnelContext>();
        private Timer _pingTimer;
        private bool _disposed;

        public ConnectionModel Model => _model;
        public ConnectionMultiplexer Multiplexer { get; private set; }
        public IDatabase Database { get; private set; }
        public IServer Server { get; private set; }
        public int CurrentDb { get; set; }

        public RedisSession(ConnectionModel model, CommandLogService commandLog)
        {
            _model = model;
            _commandLog = commandLog;
            CurrentDb = model.LastSelectedDb;
        }

        public async Task ConnectAsync()
        {
            var options = await BuildConfigurationOptionsAsync().ConfigureAwait(false);
            Multiplexer = await ConnectionMultiplexer.ConnectAsync(options).ConfigureAwait(false);
            Database = Multiplexer.GetDatabase(CurrentDb);
            Server = GetPrimaryServer();
            _pingTimer = new Timer(_ => Ping(), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
        }

        private void Ping()
        {
            try
            {
                if (Multiplexer?.IsConnected == true)
                    Execute("PING", db => db.Ping());
            }
            catch { /* ignore ping failures */ }
        }

        public IServer GetPrimaryServer()
        {
            if (_model.IsCluster)
                return Multiplexer.GetEndPoints().Select(e => Multiplexer.GetServer(e)).FirstOrDefault(s => !s.IsReplica);
            return Multiplexer.GetServer(Multiplexer.GetEndPoints().First());
        }

        public IEnumerable<IServer> GetAllMasters()
        {
            if (_model.IsCluster)
                return Multiplexer.GetEndPoints().Select(e => Multiplexer.GetServer(e)).Where(s => !s.IsReplica);
            return new[] { GetPrimaryServer() };
        }

        public T Execute<T>(string commandName, Func<IDatabase, T> action, bool suppressLog = false)
        {
            ReadonlyCommandGuard.EnsureAllowed(commandName, _model.Readonly);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                return action(Database);
            }
            finally
            {
                sw.Stop();
                if (!suppressLog)
                    _commandLog.Log(_model.Name, commandName, sw.ElapsedMilliseconds);
            }
        }

        public async Task<T> ExecuteAsync<T>(string commandName, Func<IDatabase, Task<T>> action, bool suppressLog = false)
        {
            ReadonlyCommandGuard.EnsureAllowed(commandName, _model.Readonly);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                return await action(Database).ConfigureAwait(false);
            }
            finally
            {
                sw.Stop();
                if (!suppressLog)
                    _commandLog.Log(_model.Name, commandName, sw.ElapsedMilliseconds);
            }
        }

        public async Task ExecuteVoidAsync(string commandName, Func<IDatabase, Task> action, bool suppressLog = false)
        {
            ReadonlyCommandGuard.EnsureAllowed(commandName, _model.Readonly);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                await action(Database).ConfigureAwait(false);
            }
            finally
            {
                sw.Stop();
                if (!suppressLog)
                    _commandLog.Log(_model.Name, commandName, sw.ElapsedMilliseconds);
            }
        }

        public RedisResult ExecuteRaw(string command, bool suppressLog = false)
        {
            ReadonlyCommandGuard.EnsureAllowed(command, _model.Readonly);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var parts = ParseCommand(command);
                if (parts.Length == 0) return default(RedisResult);
                var args = parts.Skip(1).Select(p => (RedisValue)p).ToArray();
                return Database.Execute(parts[0], args);
            }
            finally
            {
                sw.Stop();
                if (!suppressLog)
                    _commandLog.Log(_model.Name, command, sw.ElapsedMilliseconds);
            }
        }

        public static string[] ParseCommand(string command)
        {
            var matches = Regex.Matches(command.Trim(), @"[^\s""']+|""([^""]*)""|'([^']*)'");
            var parts = new List<string>();
            foreach (Match m in matches)
            {
                if (m.Groups[1].Success) parts.Add(m.Groups[1].Value);
                else if (m.Groups[2].Success) parts.Add(m.Groups[2].Value);
                else parts.Add(m.Value);
            }
            return parts.ToArray();
        }

        private async Task<ConfigurationOptions> BuildConfigurationOptionsAsync()
        {
            if (_model.IsSentinel && _model.Ssh?.Enabled == true)
                return await SshSentinelTunnelBuilder.BuildAsync(_model, _tunnels).ConfigureAwait(false);
            if (_model.IsCluster && _model.Ssh?.Enabled == true)
                return await SshClusterTunnelBuilder.BuildAsync(_model, _tunnels).ConfigureAwait(false);
            if (_model.Ssh?.Enabled == true)
                return SshStandaloneTunnelBuilder.Build(_model, _tunnels);

            return BuildDirectOptions(_model.Host, _model.Port);
        }

        private ConfigurationOptions BuildDirectOptions(string host, int port)
        {
            var options = new ConfigurationOptions
            {
                AbortOnConnectFail = false,
                ConnectTimeout = 10000,
                SyncTimeout = 30000,
                AllowAdmin = true
            };

            if (_model.IsSentinel)
            {
                options.ServiceName = _model.SentinelMasterName;
                options.TieBreaker = "";
                options.CommandMap = CommandMap.Sentinel;
                foreach (var node in _model.SentinelNodes ?? new List<string>())
                {
                    if (string.IsNullOrWhiteSpace(node)) continue;
                    var parts = node.Split(':');
                    options.EndPoints.Add(parts[0], parts.Length > 1 ? int.Parse(parts[1]) : 26379);
                }
            }
            else if (_model.IsCluster)
            {
                options = ConfigurationOptions.Parse($"{host}:{port}");
                options.AbortOnConnectFail = false;
                options.AllowAdmin = true;
            }
            else
            {
                options.EndPoints.Add(host, port);
                options.DefaultDatabase = _model.Database;
            }

            ApplyAuthAndTls(options);
            return options;
        }

        private void ApplyAuthAndTls(ConfigurationOptions options)
        {
            if (!string.IsNullOrEmpty(_model.Password))
                options.Password = _model.Password;
            if (!string.IsNullOrEmpty(_model.Username))
                options.User = _model.Username;

            if (_model.Tls?.Enabled == true)
            {
                options.Ssl = true;
                if (!string.IsNullOrEmpty(_model.Tls.ServerName))
                    options.SslHost = _model.Tls.ServerName;

                options.CertificateValidation += (_, cert, _, errors) =>
                {
                    if (_model.Tls.SkipCertValidation) return true;
                    return errors == System.Net.Security.SslPolicyErrors.None;
                };

                if (!string.IsNullOrEmpty(_model.Tls.ClientCertPath) && File.Exists(_model.Tls.ClientCertPath))
                {
                    var cert = new X509Certificate2(_model.Tls.ClientCertPath);
                    options.CertificateSelection += (_, _, _, _, _) => cert;
                }
            }
        }

        public void ChangeDatabase(int db)
        {
            CurrentDb = db;
            Database = Multiplexer.GetDatabase(db);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _pingTimer?.Dispose();
            Multiplexer?.Dispose();
            foreach (var t in _tunnels) t.Dispose();
            _tunnels.Clear();
        }
    }

    public class RedisConnectionService
    {
        private readonly CommandLogService _commandLog;
        private readonly Dictionary<string, RedisSession> _sessions = new Dictionary<string, RedisSession>();

        public RedisConnectionService(CommandLogService commandLog)
        {
            _commandLog = commandLog;
        }

        public async Task<RedisSession> ConnectAsync(ConnectionModel model)
        {
            Disconnect(model.Id);
            var session = new RedisSession(model, _commandLog);
            await session.ConnectAsync().ConfigureAwait(false);
            _sessions[model.Id] = session;
            return session;
        }

        public RedisSession GetSession(string connectionId)
        {
            _sessions.TryGetValue(connectionId, out var session);
            return session;
        }

        public void Disconnect(string connectionId)
        {
            if (_sessions.TryGetValue(connectionId, out var session))
            {
                session.Dispose();
                _sessions.Remove(connectionId);
            }
        }

        public void DisconnectAll()
        {
            foreach (var s in _sessions.Values.ToList()) s.Dispose();
            _sessions.Clear();
        }
    }
}
