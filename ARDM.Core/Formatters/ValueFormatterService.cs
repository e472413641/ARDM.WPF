using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;

namespace ARDM.Core.Formatters
{
    public interface IValueFormatter
    {
        string Name { get; }
        string Format(byte[] data, string key = null);
        bool CanEdit { get; }
    }

    public class TextFormatter : IValueFormatter
    {
        public string Name => "Text";
        public bool CanEdit => true;
        public string Format(byte[] data, string key = null) => data == null ? string.Empty : Encoding.UTF8.GetString(data);
    }

    public class HexFormatter : IValueFormatter
    {
        public string Name => "Hex";
        public bool CanEdit => false;
        public string Format(byte[] data, string key = null)
        {
            if (data == null || data.Length == 0) return string.Empty;
            return BitConverter.ToString(data).Replace("-", " ");
        }
    }

    public class BinaryFormatter : IValueFormatter
    {
        public string Name => "Binary";
        public bool CanEdit => false;
        public string Format(byte[] data, string key = null)
        {
            if (data == null) return string.Empty;
            var sb = new StringBuilder();
            foreach (var b in data)
                sb.Append(b >= 32 && b < 127 ? (char)b : '.');
            return sb.ToString();
        }
    }

    public class JsonFormatter : IValueFormatter
    {
        public string Name => "JSON";
        public bool CanEdit => true;
        public string Format(byte[] data, string key = null)
        {
            if (data == null || data.Length == 0) return string.Empty;
            var text = Encoding.UTF8.GetString(data);
            try
            {
                return JsonConvert.SerializeObject(JsonConvert.DeserializeObject(text), Formatting.Indented);
            }
            catch
            {
                return text;
            }
        }
    }

    public class GzipFormatter : IValueFormatter
    {
        public string Name => "Gzip";
        public bool CanEdit => false;
        public string Format(byte[] data, string key = null)
        {
            if (data == null || data.Length < 2) return string.Empty;
            try
            {
                using (var input = new MemoryStream(data))
                using (var gzip = new GZipStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    gzip.CopyTo(output);
                    return Encoding.UTF8.GetString(output.ToArray());
                }
            }
            catch (Exception ex) { return $"Decompress failed: {ex.Message}"; }
        }
    }

    public class DeflateFormatter : IValueFormatter
    {
        public string Name => "Deflate";
        public bool CanEdit => false;
        public string Format(byte[] data, string key = null)
        {
            if (data == null) return string.Empty;
            try
            {
                using (var input = new MemoryStream(data))
                using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    deflate.CopyTo(output);
                    return Encoding.UTF8.GetString(output.ToArray());
                }
            }
            catch (Exception ex) { return $"Decompress failed: {ex.Message}"; }
        }
    }

    public class OverSizeFormatter : IValueFormatter
    {
        public string Name => "OverSize";
        public bool CanEdit => false;
        private const int MaxDisplay = 10240;

        public string Format(byte[] data, string key = null)
        {
            if (data == null) return string.Empty;
            if (data.Length <= MaxDisplay)
                return Encoding.UTF8.GetString(data);
            return Encoding.UTF8.GetString(data, 0, MaxDisplay) + $"\n... ({data.Length - MaxDisplay} more bytes)";
        }
    }

    public class CustomFormatter : IValueFormatter
    {
        private readonly string _command;
        public string Name { get; }
        public bool CanEdit => false;

        public CustomFormatter(string name, string command)
        {
            Name = name;
            _command = command;
        }

        public string Format(byte[] data, string key = null)
        {
            if (string.IsNullOrWhiteSpace(_command)) return string.Empty;
            var hex = data == null ? string.Empty : BitConverter.ToString(data).Replace("-", string.Empty);
            var hexFile = Path.GetTempFileName();
            try
            {
                if (data != null) File.WriteAllBytes(hexFile, data);
                var cmd = _command
                    .Replace("{KEY}", key ?? string.Empty)
                    .Replace("{VALUE}", data == null ? string.Empty : Encoding.UTF8.GetString(data))
                    .Replace("{HEX}", hex)
                    .Replace("{HEX_FILE}", hexFile);

                var psi = new ProcessStartInfo("cmd.exe", $"/c {cmd}")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    var output = p.StandardOutput.ReadToEnd();
                    var error = p.StandardError.ReadToEnd();
                    p.WaitForExit(5000);
                    return string.IsNullOrEmpty(error) ? output : output + "\n" + error;
                }
            }
            finally
            {
                try { if (File.Exists(hexFile)) File.Delete(hexFile); } catch { }
            }
        }
    }

    public class ValueFormatterService
    {
        private readonly List<IValueFormatter> _formatters = new List<IValueFormatter>();

        public ValueFormatterService()
        {
            RegisterDefaults();
        }

        private void RegisterDefaults()
        {
            _formatters.Add(new TextFormatter());
            _formatters.Add(new HexFormatter());
            _formatters.Add(new BinaryFormatter());
            _formatters.Add(new JsonFormatter());
            _formatters.Add(new GzipFormatter());
            _formatters.Add(new DeflateFormatter());
            _formatters.Add(new OverSizeFormatter());
        }

        public IReadOnlyList<IValueFormatter> Formatters => _formatters;

        public void RegisterCustom(string name, string command)
        {
            _formatters.Add(new CustomFormatter(name, command));
        }

        public void LoadCustomFormatters(IEnumerable<Models.CustomFormatterModel> models)
        {
            foreach (var m in models ?? Array.Empty<Models.CustomFormatterModel>())
                RegisterCustom(m.Name, m.Command);
        }

        public string AutoDetectFormat(byte[] data)
        {
            if (data == null || data.Length == 0) return string.Empty;
            var text = Encoding.UTF8.GetString(data);
            try
            {
                JsonConvert.DeserializeObject(text);
                return new JsonFormatter().Format(data);
            }
            catch
            {
                return new TextFormatter().Format(data);
            }
        }

        public string Format(string formatterName, byte[] data, string key = null)
        {
            foreach (var f in _formatters)
            {
                if (string.Equals(f.Name, formatterName, StringComparison.OrdinalIgnoreCase))
                    return f.Format(data, key);
            }
            return new TextFormatter().Format(data, key);
        }
    }
}
