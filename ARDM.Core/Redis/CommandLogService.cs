using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using ARDM.Core.Models;

namespace ARDM.Core.Redis
{
    public class CommandLogService
    {
        private readonly object _lock = new object();
        private readonly List<CommandLogEntry> _entries = new List<CommandLogEntry>();
        public const int MaxEntries = 5000;

        public event EventHandler CommandLogged;

        public IReadOnlyList<CommandLogEntry> Entries
        {
            get
            {
                lock (_lock) return _entries.ToList();
            }
        }

        public void Log(string connectionName, string command, long elapsedMs)
        {
            lock (_lock)
            {
                _entries.Insert(0, new CommandLogEntry
                {
                    Timestamp = DateTime.Now,
                    ConnectionName = connectionName,
                    Command = command,
                    ElapsedMs = elapsedMs
                });
                if (_entries.Count > MaxEntries)
                    _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
            }
            CommandLogged?.Invoke(this, EventArgs.Empty);
        }

        public void Clear()
        {
            lock (_lock) _entries.Clear();
            CommandLogged?.Invoke(this, EventArgs.Empty);
        }
    }

    public class CommandExecutionContext
    {
        public bool SuppressLogging { get; set; }
    }
}
