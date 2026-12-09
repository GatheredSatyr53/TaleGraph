using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TaleGraph.Infrastructure
{
    public interface IRecentProjectsService
    {
        IReadOnlyList<string> Load();
        void Touch(string path);
        void Remove(string path);
    }

    public class RecentProjectsService : IRecentProjectsService
    {
        const int MaxRecent = 20;

        static string StorePath
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaleGraph");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "recent.json");
            }
        }

        List<string> Read()
        {
            if (!File.Exists(StorePath)) return new List<string>();
            try
            {
                var json = File.ReadAllText(StorePath);
                return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
            }
            catch
            {
                return new List<string>();
            }
        }

        void Write(List<string> list)
        {
            File.WriteAllText(StorePath, JsonSerializer.Serialize(list));
        }

        public IReadOnlyList<string> Load() => Read();

        public void Touch(string path)
        {
            var list = Read();
            list.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, path);
            if (list.Count > MaxRecent)
                list = list.Take(MaxRecent).ToList();
            Write(list);
        }

        public void Remove(string path)
        {
            var list = Read();
            list.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            Write(list);
        }
    }
}
