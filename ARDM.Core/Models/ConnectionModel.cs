using System;
using System.Collections.Generic;

namespace ARDM.Core.Models
{
    public class ConnectionModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "New Connection";
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 6379;
        public string Password { get; set; }
        public string Username { get; set; }
        public int Database { get; set; }
        public bool IsCluster { get; set; }
        public bool IsSentinel { get; set; }
        public string SentinelMasterName { get; set; }
        public List<string> SentinelNodes { get; set; } = new List<string>();
        public SshSettings Ssh { get; set; } = new SshSettings();
        public TlsSettings Tls { get; set; } = new TlsSettings();
        public bool Readonly { get; set; }
        public string KeySeparator { get; set; } = ":";
        public string ColorTag { get; set; } = "#409EFF";
        public int LastSelectedDb { get; set; }
        public Dictionary<int, string> DbLabels { get; set; } = new Dictionary<int, string>();

        public ConnectionModel Clone()
        {
            return new ConnectionModel
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = Name + " (Copy)",
                Host = Host,
                Port = Port,
                Password = Password,
                Username = Username,
                Database = Database,
                IsCluster = IsCluster,
                IsSentinel = IsSentinel,
                SentinelMasterName = SentinelMasterName,
                SentinelNodes = new List<string>(SentinelNodes ?? new List<string>()),
                Ssh = Ssh?.Clone() ?? new SshSettings(),
                Tls = Tls?.Clone() ?? new TlsSettings(),
                Readonly = Readonly,
                KeySeparator = KeySeparator,
                ColorTag = ColorTag,
                LastSelectedDb = LastSelectedDb,
                DbLabels = new Dictionary<int, string>(DbLabels ?? new Dictionary<int, string>())
            };
        }
    }

    public class SshSettings
    {
        public bool Enabled { get; set; }
        public string Host { get; set; }
        public int Port { get; set; } = 22;
        public string Username { get; set; }
        public string Password { get; set; }
        public string PrivateKeyPath { get; set; }
        public string Passphrase { get; set; }
        public int TimeoutSeconds { get; set; } = 10;

        public SshSettings Clone()
        {
            return new SshSettings
            {
                Enabled = Enabled,
                Host = Host,
                Port = Port,
                Username = Username,
                Password = Password,
                PrivateKeyPath = PrivateKeyPath,
                Passphrase = Passphrase,
                TimeoutSeconds = TimeoutSeconds
            };
        }
    }

    public class TlsSettings
    {
        public bool Enabled { get; set; }
        public string CaCertPath { get; set; }
        public string ClientCertPath { get; set; }
        public string PrivateKeyPath { get; set; }
        public string ServerName { get; set; }
        public bool SkipCertValidation { get; set; } = true;

        public TlsSettings Clone()
        {
            return new TlsSettings
            {
                Enabled = Enabled,
                CaCertPath = CaCertPath,
                ClientCertPath = ClientCertPath,
                PrivateKeyPath = PrivateKeyPath,
                ServerName = ServerName,
                SkipCertValidation = SkipCertValidation
            };
        }
    }
}
