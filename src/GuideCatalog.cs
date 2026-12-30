using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace VisionDesk
{
    public sealed class GuidePage
    {
        public string Title { get; set; }
        public string Text { get; set; }
        public string Url { get; set; }
    }

    public sealed class GameGuide
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string[] Processes { get; set; }
        public GuidePage[] Pages { get; set; }
    }

    // Providers are selected at build time. Loading a catalog never loads plug-ins.
    public interface IGameGuideProvider
    {
        GameGuide[] All { get; }
        int Errors { get; }
        void Reload();
        GameGuide Find(string exeName);
        GameGuide ById(string id);
    }

    internal sealed class GuideCatalog : IGameGuideProvider
    {
        private readonly string builtinDir, userDir;
        private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        private readonly Dictionary<string, GameGuide> ids = new Dictionary<string, GameGuide>(Names);
        private readonly Dictionary<string, GameGuide> aliases = new Dictionary<string, GameGuide>(Names);
        public GameGuide[] All { get; private set; }
        public int Errors { get; private set; }

        public GuideCatalog(string builtinDir, string userDir)
        {
            this.builtinDir = builtinDir;
            this.userDir = userDir;
            Reload();
        }

        public void Reload()
        {
            Errors = 0;
            ids.Clear();
            aliases.Clear();
            var guides = new List<GameGuide>();
            ReadDirectory(builtinDir, guides);
            ReadDirectory(userDir, guides);
            foreach (var guide in guides) ids[guide.Id] = guide;
            // Resolve IDs first, so replacing a guide also removes its old aliases.
            foreach (var guide in guides)
                if (ids[guide.Id] == guide)
                    foreach (var exe in guide.Processes) aliases[exe] = guide;
            var sorted = new List<GameGuide>(ids.Values);
            sorted.Sort(delegate(GameGuide a, GameGuide b) {
                if (a.Id == b.Id) return 0;
                if (a.Id == "general" || b.Id == "general") return a.Id == "general" ? -1 : 1;
                int order = Names.Compare(a.Name, b.Name);
                return order != 0 ? order : Names.Compare(a.Id, b.Id);
            });
            All = sorted.ToArray();
        }

        public GameGuide Find(string exeName)
        {
            GameGuide g;
            string key = ProcessName(exeName);
            return key != null && aliases.TryGetValue(key, out g) ? g : null;
        }

        public GameGuide ById(string id)
        {
            GameGuide g;
            return id != null && ids.TryGetValue(id.Trim(), out g) ? g : null;
        }

        private static string ProcessName(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;
            string name = value.Trim();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            if (name.Length == 0 || name.Length > 128 || name.EndsWith(".") || name.EndsWith(" ")
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            return name;
        }

        private static bool IsDirectory(DirectoryInfo directory)
        {
            if (directory.Parent != null && !IsDirectory(directory.Parent)) return false;
            FileAttributes flags;
            try { flags = File.GetAttributes(directory.FullName); }
            catch (DirectoryNotFoundException) { return false; }
            catch (FileNotFoundException) { return false; }
            if ((flags & FileAttributes.ReparsePoint) != 0 || (flags & FileAttributes.Directory) == 0)
                throw new InvalidDataException();
            return true;
        }

        private void ReadDirectory(string location, List<GameGuide> guides)
        {
            if (String.IsNullOrWhiteSpace(location)) return;
            try
            {
                string folder = Path.GetFullPath(location);
                if (folder.StartsWith(@"\\", StringComparison.Ordinal) ||
                    new DriveInfo(Path.GetPathRoot(folder)).DriveType == DriveType.Network)
                    throw new InvalidDataException();
                var dir = new DirectoryInfo(folder);
                if (!IsDirectory(dir)) return;
                var files = new List<FileInfo>();
                foreach (var file in dir.EnumerateFiles("*.json", SearchOption.TopDirectoryOnly))
                {
                    if (!Names.Equals(file.Extension, ".json")) continue;
                    if (files.Count == 128) { Errors++; break; }
                    files.Add(file);
                }
                files.Sort((a,b) => Names.Compare(a.Name, b.Name));
                foreach (var file in files)
                {
                    try { guides.Add(ReadGuide(file)); }
                    catch (Exception) { Errors++; }
                }
            }
            catch (Exception) { Errors++; }
        }

        private static GameGuide ReadGuide(FileInfo file)
        {
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
            string data;
            using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length == 0 || stream.Length > 65536) throw new InvalidDataException();
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true), false))
                    data = reader.ReadToEnd().TrimStart('\uFEFF');
            }
            var serializer = new JavaScriptSerializer { MaxJsonLength = 65536, RecursionLimit = 8 };
            var fields = (Map)serializer.DeserializeObject(data);
            if (fields.Count != 4) throw new InvalidDataException();
            string id = Field(fields, "Id", 64).ToLowerInvariant();
            if (!Regex.IsMatch(id, @"\A[a-z0-9][a-z0-9_-]*\z")) throw new InvalidDataException();
            var names = (IList)fields["Processes"];
            var pages = (IList)fields["Pages"];
            if (names.Count > 32 || pages.Count < 1 || pages.Count > 24) throw new InvalidDataException();
            var guide = new GameGuide {
                Id = id, Name = Field(fields, "Name", 48),
                Processes = new string[names.Count], Pages = new GuidePage[pages.Count]
            };
            for (int i = 0; i < names.Count; i++)
            {
                string key = ProcessName(names[i] as string);
                if (key == null) throw new InvalidDataException();
                guide.Processes[i] = key;
            }
            for (int i = 0; i < pages.Count; i++)
            {
                var page = (Map)pages[i];
                if (page.Count != (page.ContainsKey("Url") ? 3 : 2)) throw new InvalidDataException();
                string url = page.ContainsKey("Url") ? (string)page["Url"] : "";
                guide.Pages[i] = new GuidePage {
                    Title = Field(page, "Title", 32), Text = Field(page, "Text", 160), Url = Https(url)
                };
            }
            return guide;
        }

        private static string Field(Map fields, string key, int limit)
        {
            var text = ((string)fields[key]).Replace("\r\n", "\n").Trim();
            if (text.Length == 0 || text.Length > limit || text.Split('\n').Length > 6)
                throw new InvalidDataException();
            foreach (var c in text)
                if (Char.IsControl(c) && !(key == "Text" && c == '\n')) throw new InvalidDataException();
            return text;
        }

        private static string Https(string value)
        {
            if (String.IsNullOrEmpty(value)) return "";
            Uri url=GuideLink.Check(value);
            if(url==null)throw new InvalidDataException();
            return url.AbsoluteUri;
        }
    }
}
