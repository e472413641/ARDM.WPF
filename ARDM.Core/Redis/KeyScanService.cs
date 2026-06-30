using System;

using System.Collections.Generic;

using System.Linq;

using System.Text;

using System.Threading;

using System.Threading.Tasks;

using ARDM.Core.Models;

using StackExchange.Redis;



namespace ARDM.Core.Redis

{

    public class KeyScanService

    {

        public async Task<List<string>> ScanKeysAsync(

            RedisSession session,

            string pattern,

            int batchSize,

            bool loadAll,

            bool exactMatch,

            IProgress<int> progress,

            CancellationToken cancellationToken)

        {

            var keys = new List<string>();

            if (session?.Server == null) return keys;



            var effectivePattern = string.IsNullOrWhiteSpace(pattern) ? "*" : pattern.Trim();



            if (exactMatch)

            {

                if (!HasGlobChars(effectivePattern))

                {

                    var exists = await session.ExecuteAsync("EXISTS",

                        db => db.KeyExistsAsync(effectivePattern)).ConfigureAwait(false);

                    if (exists)

                        keys.Add(effectivePattern);

                    progress?.Report(keys.Count);

                    return keys;

                }



                effectivePattern = EscapeGlobPattern(effectivePattern);

            }



            await Task.Run(() =>

            {

                var seen = new HashSet<string>(StringComparer.Ordinal);

                foreach (var server in session.GetAllMasters())

                {

                    foreach (var key in server.Keys(session.CurrentDb, effectivePattern, batchSize))

                    {

                        cancellationToken.ThrowIfCancellationRequested();

                        var keyStr = key.ToString();

                        if (!seen.Add(keyStr)) continue;



                        keys.Add(keyStr);

                        if (keys.Count % batchSize == 0)

                            progress?.Report(keys.Count);

                        if (!loadAll && keys.Count >= batchSize)

                            return;

                    }



                    if (!loadAll && keys.Count >= batchSize)

                        return;

                }

            }, cancellationToken).ConfigureAwait(false);



            progress?.Report(keys.Count);

            return keys;

        }



        private static bool HasGlobChars(string pattern)

        {

            return pattern.IndexOf('*') >= 0

                || pattern.IndexOf('?') >= 0

                || pattern.IndexOf('[') >= 0;

        }



        private static string EscapeGlobPattern(string pattern)

        {

            var sb = new StringBuilder(pattern.Length * 2);

            foreach (var c in pattern)

            {

                if (c == '*' || c == '?' || c == '[' || c == '\\')

                    sb.Append('\\');

                sb.Append(c);

            }

            return sb.ToString();

        }



        public List<KeyTreeNode> BuildTree(IEnumerable<string> keys, string separator)

        {

            var root = new Dictionary<string, KeyTreeNode>(StringComparer.Ordinal);

            foreach (var key in keys.OrderBy(k => k))

            {

                var parts = key.Split(new[] { separator }, StringSplitOptions.None);

                Dictionary<string, KeyTreeNode> current = root;

                var path = string.Empty;



                for (var i = 0; i < parts.Length; i++)

                {

                    path = i == 0 ? parts[i] : path + separator + parts[i];

                    if (!current.TryGetValue(parts[i], out var node))

                    {

                        node = new KeyTreeNode

                        {

                            Name = parts[i],

                            FullPath = path,

                            IsLeaf = i == parts.Length - 1

                        };

                        current[parts[i]] = node;

                    }

                    else if (i == parts.Length - 1)

                    {

                        node.IsLeaf = true;

                    }



                    if (i < parts.Length - 1)

                    {

                        if (node.Children == null)

                            node.Children = new List<KeyTreeNode>();

                        current = node.Children.ToDictionary(c => c.Name, c => c, StringComparer.Ordinal);

                    }

                }

            }



            return root.Values.OrderBy(n => n.Name).ToList();

        }



        public async Task<List<DbInfo>> GetDatabasesAsync(RedisSession session)

        {

            var result = new List<DbInfo>();

            if (session?.Server == null) return result;



            var info = await session.Server.InfoAsync("keyspace").ConfigureAwait(false);

            foreach (var group in info)

            {

                foreach (var item in group)

                {

                    if (!item.Key.StartsWith("db", StringComparison.OrdinalIgnoreCase)) continue;

                    var dbIndex = int.Parse(item.Key.Substring(2));

                    var parsed = ParseKeyspace(item.Value);

                    parsed.Index = dbIndex;

                    if (session.Model.DbLabels != null && session.Model.DbLabels.TryGetValue(dbIndex, out var label))

                        parsed.CustomName = label;

                    result.Add(parsed);

                }

            }



            if (result.Count == 0)

            {

                for (var i = 0; i < 16; i++)

                {

                    result.Add(new DbInfo

                    {

                        Index = i,

                        CustomName = session.Model.DbLabels?.ContainsKey(i) == true

                            ? session.Model.DbLabels[i] : null

                    });

                }

            }



            return result.OrderBy(d => d.Index).ToList();

        }



        private static DbInfo ParseKeyspace(string value)

        {

            var info = new DbInfo();

            foreach (var part in value.Split(','))

            {

                var kv = part.Split('=');

                if (kv.Length != 2) continue;

                switch (kv[0].Trim())

                {

                    case "keys": info.Keys = long.Parse(kv[1]); break;

                    case "expires": info.Expires = long.Parse(kv[1]); break;

                    case "avg_ttl": info.AvgTtl = double.Parse(kv[1]); break;

                }

            }

            return info;

        }

    }

}


