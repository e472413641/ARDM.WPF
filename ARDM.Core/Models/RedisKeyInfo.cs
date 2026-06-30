namespace ARDM.Core.Models
{
    public class RedisKeyInfo
    {
        public string Key { get; set; }
        public string Type { get; set; }
        public long? Ttl { get; set; }
        public long? MemoryUsage { get; set; }
    }

    public class DbInfo
    {
        public int Index { get; set; }
        public long Keys { get; set; }
        public long Expires { get; set; }
        public double AvgTtl { get; set; }
        public string CustomName { get; set; }

        public string DisplayName => string.IsNullOrEmpty(CustomName)
            ? $"DB{Index} ({Keys} keys)"
            : $"{CustomName} ({Keys} keys)";
    }

    public class CommandLogEntry
    {
        public System.DateTime Timestamp { get; set; }
        public string Command { get; set; }
        public long ElapsedMs { get; set; }
        public string ConnectionName { get; set; }
    }

    public class SlowLogEntry
    {
        public long Id { get; set; }
        public System.DateTime Timestamp { get; set; }
        public long DurationMicroseconds { get; set; }
        public string[] Command { get; set; }
        public string ClientAddress { get; set; }
        public string Node { get; set; }
        public string CommandText => Command == null ? string.Empty : string.Join(" ", Command);
    }

    public class MemoryAnalysisEntry
    {
        public string Key { get; set; }
        public string Type { get; set; }
        public long MemoryBytes { get; set; }
        public long? Ttl { get; set; }
    }

    public class CustomFormatterModel
    {
        public string Name { get; set; }
        public string Command { get; set; }
        public string Description { get; set; }
    }

    public enum TabType
    {
        Status,
        KeyDetail,
        Cli,
        SlowLog,
        MemoryAnalysis
    }

    public class KeyTreeNode
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public bool IsLeaf { get; set; }
        public System.Collections.Generic.List<KeyTreeNode> Children { get; set; } = new System.Collections.Generic.List<KeyTreeNode>();
    }
}
