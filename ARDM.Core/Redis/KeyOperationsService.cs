using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ARDM.Core.Models;
using Newtonsoft.Json;
using StackExchange.Redis;

namespace ARDM.Core.Redis
{
    public class KeyOperationsService
    {
        public async Task<RedisKeyInfo> GetKeyInfoAsync(RedisSession session, string key)
        {
            var type = await session.ExecuteAsync("TYPE", db => db.KeyTypeAsync(key)).ConfigureAwait(false);
            var ttl = await session.ExecuteAsync("TTL", db => db.KeyTimeToLiveAsync(key)).ConfigureAwait(false);
            long? memory = null;
            try
            {
                var result = session.ExecuteRaw($"MEMORY USAGE {QuoteKey(key)}", suppressLog: true);
                if (!result.IsNull) memory = (long)result;
            }
            catch { /* MEMORY USAGE may not be available */ }

            return new RedisKeyInfo
            {
                Key = key,
                Type = type.ToString().ToLowerInvariant(),
                Ttl = ttl?.TotalSeconds >= 0 ? (long?)ttl.Value.TotalSeconds : null,
                MemoryUsage = memory
            };
        }

        public async Task<string> GetStringAsync(RedisSession session, string key)
        {
            var value = await session.ExecuteAsync("GET", db => db.StringGetAsync(key)).ConfigureAwait(false);
            return value.ToString();
        }

        public async Task SetStringAsync(RedisSession session, string key, string value)
        {
            await session.ExecuteAsync("SET", db => db.StringSetAsync(key, value)).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, string>> GetHashAsync(RedisSession session, string key)
        {
            var entries = await session.ExecuteAsync("HGETALL", db => db.HashGetAllAsync(key)).ConfigureAwait(false);
            return entries.ToDictionary(e => e.Name.ToString(), e => e.Value.ToString());
        }

        public async Task SetHashFieldAsync(RedisSession session, string key, string field, string value)
        {
            await session.ExecuteAsync("HSET", db => db.HashSetAsync(key, field, value)).ConfigureAwait(false);
        }

        public async Task DeleteHashFieldAsync(RedisSession session, string key, string field)
        {
            await session.ExecuteAsync("HDEL", db => db.HashDeleteAsync(key, field)).ConfigureAwait(false);
        }

        public async Task<List<string>> GetListAsync(RedisSession session, string key, long start = 0, long stop = -1)
        {
            var values = await session.ExecuteAsync("LRANGE", db => db.ListRangeAsync(key, start, stop)).ConfigureAwait(false);
            return values.Select(v => v.ToString()).ToList();
        }

        public async Task<List<string>> GetSetAsync(RedisSession session, string key)
        {
            var values = await session.ExecuteAsync("SMEMBERS", db => db.SetMembersAsync(key)).ConfigureAwait(false);
            return values.Select(v => v.ToString()).OrderBy(v => v).ToList();
        }

        public async Task<List<(string Member, double Score)>> GetZSetAsync(RedisSession session, string key)
        {
            var entries = await session.ExecuteAsync("ZRANGE", db => db.SortedSetRangeByRankWithScoresAsync(key)).ConfigureAwait(false);
            return entries.Select(e => (e.Element.ToString(), e.Score)).ToList();
        }

        public async Task<List<(string Id, Dictionary<string, string> Fields)>> GetStreamAsync(RedisSession session, string key, int count = 100)
        {
            var entries = await session.ExecuteAsync("XREAD", db => db.StreamRangeAsync(key, count: count)).ConfigureAwait(false);
            return entries.Select(e => (e.Id.ToString(), e.Values.ToDictionary(v => v.Name.ToString(), v => v.Value.ToString()))).ToList();
        }

        public async Task<string> GetJsonAsync(RedisSession session, string key)
        {
            try
            {
                var result = session.ExecuteRaw($"JSON.GET {QuoteKey(key)}");
                return result.ToString();
            }
            catch
            {
                return await GetStringAsync(session, key).ConfigureAwait(false);
            }
        }

        public async Task SetJsonAsync(RedisSession session, string key, string json)
        {
            session.ExecuteRaw($"JSON.SET {QuoteKey(key)} $ {QuoteValue(json)}");
            await Task.CompletedTask;
        }

        public async Task RenameKeyAsync(RedisSession session, string oldKey, string newKey)
        {
            await session.ExecuteAsync("RENAME", db => db.KeyRenameAsync(oldKey, newKey)).ConfigureAwait(false);
        }

        public async Task DeleteKeyAsync(RedisSession session, string key)
        {
            await session.ExecuteAsync("DEL", db => db.KeyDeleteAsync(key)).ConfigureAwait(false);
        }

        public async Task SetTtlAsync(RedisSession session, string key, long? seconds)
        {
            if (seconds == null || seconds < 0)
                await session.ExecuteAsync("PERSIST", db => db.KeyPersistAsync(key)).ConfigureAwait(false);
            else
                await session.ExecuteAsync("EXPIRE", db => db.KeyExpireAsync(key, TimeSpan.FromSeconds(seconds.Value))).ConfigureAwait(false);
        }

        public async Task<string> DumpKeyAsync(RedisSession session, string key)
        {
            var dump = await session.ExecuteAsync("DUMP", db => db.KeyDumpAsync(key)).ConfigureAwait(false);
            return dump == null || dump.Length == 0 ? string.Empty : Convert.ToBase64String(dump);
        }

        public async Task RestoreKeyAsync(RedisSession session, string key, string dumpBase64, long? ttlMs = null)
        {
            var bytes = Convert.FromBase64String(dumpBase64);
            await session.ExecuteVoidAsync("RESTORE", db => db.KeyRestoreAsync(key, bytes, ttlMs.HasValue ? TimeSpan.FromMilliseconds(ttlMs.Value) : (TimeSpan?)null)).ConfigureAwait(false);
        }

        public async Task FlushDbAsync(RedisSession session)
        {
            await session.Server.FlushDatabaseAsync(session.CurrentDb).ConfigureAwait(false);
        }

        public async Task CreateKeyAsync(RedisSession session, string key, string type)
        {
            switch (type.ToLowerInvariant())
            {
                case "string":
                    await SetStringAsync(session, key, string.Empty);
                    break;
                case "hash":
                    await SetHashFieldAsync(session, key, "field", "value");
                    break;
                case "list":
                    await session.ExecuteAsync("LPUSH", db => db.ListLeftPushAsync(key, "value")).ConfigureAwait(false);
                    break;
                case "set":
                    await session.ExecuteAsync("SADD", db => db.SetAddAsync(key, "value")).ConfigureAwait(false);
                    break;
                case "zset":
                    await session.ExecuteAsync("ZADD", db => db.SortedSetAddAsync(key, "member", 0)).ConfigureAwait(false);
                    break;
                case "stream":
                    await session.ExecuteAsync("XADD", db => db.StreamAddAsync(key, "field", "value")).ConfigureAwait(false);
                    break;
                default:
                    await SetStringAsync(session, key, "{}");
                    break;
            }
        }

        public async Task ImportKeysFromFileAsync(RedisSession session, string filePath)
        {
            foreach (var line in File.ReadAllLines(filePath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                var parts = line.Split('\t');
                if (parts.Length < 2) continue;
                var key = parts[0];
                var dump = parts[1];
                await RestoreKeyAsync(session, key, dump).ConfigureAwait(false);
            }
        }

        public async Task ExportKeysToFileAsync(RedisSession session, IEnumerable<string> keys, string filePath)
        {
            var lines = new List<string>();
            foreach (var key in keys)
            {
                var dump = await DumpKeyAsync(session, key).ConfigureAwait(false);
                lines.Add($"{key}\t{dump}");
            }
            File.WriteAllLines(filePath, lines);
        }

        public async Task ExecuteCommandsFromFileAsync(RedisSession session, string filePath)
        {
            foreach (var line in File.ReadAllLines(filePath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                session.ExecuteRaw(line.Trim());
                await Task.Delay(1).ConfigureAwait(false);
            }
        }

        private static string QuoteKey(string key) => key.Contains(" ") ? $"\"{key}\"" : key;
        private static string QuoteValue(string value) => JsonConvert.SerializeObject(value);
    }

    public class ServerInfoService
    {
        public async Task<Dictionary<string, string>> GetInfoAsync(RedisSession session, string section = "default")
        {
            var groups = await session.Server.InfoAsync(section).ConfigureAwait(false);
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in groups)
                foreach (var item in group)
                    dict[$"{group.Key}:{item.Key}"] = item.Value;
            return dict;
        }

        public async Task<List<SlowLogEntry>> GetSlowLogAsync(RedisSession session, int count = 128)
        {
            var entries = new List<SlowLogEntry>();
            foreach (var server in session.GetAllMasters())
            {
                var logs = await server.SlowlogGetAsync(count).ConfigureAwait(false);
                foreach (var log in logs)
                {
                    entries.Add(new SlowLogEntry
                    {
                        Id = log.UniqueId,
                        Timestamp = log.Time,
                        DurationMicroseconds = (long)log.Duration.TotalMilliseconds * 1000,
                        Command = log.Arguments?.Select(a => a.ToString()).ToArray() ?? Array.Empty<string>(),
                        ClientAddress = string.Empty,
                        Node = server.EndPoint.ToString()
                    });
                }
            }
            return entries.OrderByDescending(e => e.Timestamp).ToList();
        }

        public async Task<List<MemoryAnalysisEntry>> AnalyzeMemoryAsync(
            RedisSession session,
            string pattern,
            int maxKeys,
            IProgress<int> progress,
            System.Threading.CancellationToken cancellationToken)
        {
            var result = new List<MemoryAnalysisEntry>();
            var count = 0;
            foreach (var key in session.Server.Keys(session.CurrentDb, pattern ?? "*"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var info = await new KeyOperationsService().GetKeyInfoAsync(session, key).ConfigureAwait(false);
                result.Add(new MemoryAnalysisEntry
                {
                    Key = info.Key,
                    Type = info.Type,
                    MemoryBytes = info.MemoryUsage ?? 0,
                    Ttl = info.Ttl
                });
                count++;
                progress?.Report(count);
                if (count >= maxKeys) break;
            }
            return result.OrderByDescending(r => r.MemoryBytes).ToList();
        }
    }
}
