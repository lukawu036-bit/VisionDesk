// From VisionDesk: csc /r:System.Web.Extensions.dll /out:tests\GuideTests.exe src\GuideCatalog.cs src\GuideLink.cs tests\GuideTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace VisionDesk
{
    internal static class GuideTests
    {
        private static int checks;
        private static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("GuideCatalog: " + label);
            checks++;
        }

        private static string Example(string id, string exe, string reference)
        {
            return new JavaScriptSerializer().Serialize(new {
                Id = id, Name = "我的攻略", Processes = new[] { exe },
                Pages = new[] { new { Title = "起步", Text = "第一行\r\n第二行", Url = reference } }
            });
        }

        private static string BuiltinDirectory()
        {
            var dir = new DirectoryInfo(Environment.CurrentDirectory);
            if (Directory.Exists(Path.Combine(dir.FullName, "VisionDesk", "guides")))
                return Path.Combine(dir.FullName, "VisionDesk", "guides");
            while (dir != null)
            {
                var path = Path.Combine(dir.FullName, "guides");
                if (Directory.Exists(path)) return path;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("Start GuideTests from the VisionDesk project.");
        }

        public static void Main()
        {
            var builtin = BuiltinDirectory();
            string root = Path.Combine(Path.GetTempPath(), "VisionDesk_Guides_" + Guid.NewGuid().ToString("N"));
            if (Directory.Exists(root)) throw new IOException("Fixture already exists");
            IGameGuideProvider catalog = new GuideCatalog(builtin, root);
            Check(catalog.Errors == 0 && !Directory.Exists(root), "missing directory is not created");
            Check(catalog.All.Length >= 14 && catalog.All[0].Id == "general", "default catalog");
            foreach (var guide in catalog.All)
            {
                Check(catalog.ById(guide.Id) == guide && guide.Pages.Length >= 3 && guide.Pages.Length <= 5, guide.Id);
                foreach (var page in guide.Pages)
                {
                    int lines = page.Text.Split('\n').Length;
                    Check(lines >= 3 && lines <= 6 && page.Text.Length <= 160, guide.Id + " line budget");
                    Check(page.Url == "" || page.Url.StartsWith("https://"), guide.Id + " reference");
                }
                foreach (string exe in guide.Processes)
                    Check(catalog.Find(exe.ToUpperInvariant() + ".EXE") == guide && catalog.Find(exe) == guide, exe);
            }
            Check(catalog.Find("StardewModdingAPI.exe") == catalog.Find("Stardew Valley"), "SMAPI");
            Check(catalog.Find("ReadyOrNotSteam-Win64-Shipping").Id == "readyornot", "shipping alias");
            Check(catalog.Find("r5apex_dx12").Id == "apex" && catalog.Find("PBZ").Id == "pbz", "local aliases");
            Check(catalog.Find("unlisted") == null && catalog.Find(null) == null && catalog.ById(null) == null, "unknown");
            Check(catalog.Find(@"C:\Steam\cs2.exe") == null && catalog.ById("../general") == null, "no path lookups");
            string nested = Path.Combine(root, "nested");
            var created = new List<string>();
            Action<string,string> write = delegate(string filename, string json)
            {
                string path = Path.Combine(root, filename);
                File.WriteAllText(path, json, new UTF8Encoding(true));
                if (!created.Contains(path)) created.Add(path);
            };
            try
            {
                Directory.CreateDirectory(nested);
                write("custom.json", Example("STARDEW", "MyFarm.exe", "https://example.org/help"));
                write("extra.json", Example("custom", "cs2", ""));
                write(@"nested\ignored.json", Example("nested", "ignored", ""));
                write("ignored.txt", Example("other", "ignored", ""));
                catalog.Reload();
                Check(catalog.Errors == 0 && catalog.Find("ignored") == null, "only top-level JSON");
                Check(catalog.ById("Stardew").Name == "我的攻略" && catalog.Find("Stardew Valley") == null, "ID replaces old aliases");
                Check(catalog.Find("myfarm").Pages[0].Text == "第一行\n第二行", "BOM and CRLF");
                Check(catalog.Find("cs2").Id == "custom" && catalog.ById("cs2") != null, "user process priority");

                write("custom.json", "{");
                string[] badLinks = {
                    "file:///C:/dummy", "http://example.com", "https://localhost/a", "https://127.0.0.1/a",
                    "https://user:pw@example.com/", "https://example.com:9443/a", "javascript:alert(1)", "https://"
                };
                for (int i = 0; i < badLinks.Length; i++)
                    write("url" + i + ".json", Example("invalid", "bad", badLinks[i]));
                write("bad-id.json", Example("../bad", "bad", ""));
                write("bad-exe.json", Example("invalid", @"..\bad", ""));
                write("bad-text.json", Example("invalid", "bad", "").Replace("第一行", new string('x', 161)));
                write("too-big.json", new string(' ', 65537));
                write("extra-fields.json", Example("invalid","bad","").Insert(1, "\"Command\":\"ignored\","));
                write("manual.json", "{\"Id\":\"manual\",\"Name\":\"中文\",\"Processes\":[],\"Pages\":[{\"Title\":\"说明\",\"Text\":\"说明文字\"}]}");
                catalog.Reload();
                Check(catalog.Errors == badLinks.Length + 6, "invalid files isolated and counted");
                Check(catalog.Find("bad") == null && catalog.ById("invalid") == null, "no invalid entries");
                Check(catalog.Find("Stardew Valley").Id == "stardew" && catalog.Find("MyFarm") == null, "fallback after invalid override");
                Check(catalog.ById("manual").Pages[0].Url == "", "optional reference");
                Check(new GuideCatalog("", @"\\example.invalid\share").Errors == 1, "UNC rejected before I/O");
                Console.WriteLine("GuideCatalog: {0} checks passed", checks);
            }
            finally
            {
                foreach (var file in created) File.Delete(file);
                if (Directory.Exists(nested)) Directory.Delete(nested);
                if (Directory.Exists(root)) Directory.Delete(root);
            }
        }
    }
}
