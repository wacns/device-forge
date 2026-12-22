using System;
using System.IO;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// The shelf of best phones, one per company (Core: CompanyShelf), in shelf.json beside the saves folder: it outlives the
    /// saves. Written through a temp file; a file that cannot be read gives the copy before it, else an empty shelf.
    /// </summary>
    public static class ShelfStore
    {
        private static CompanyShelf _shelf;
        private static string _from;

        private static string FilePath { get { return Path.Combine(ResumeState.Folder, "shelf.json"); } }

        public static CompanyShelf Load()
        {
            string path = FilePath;
            if (_shelf != null && _from == path) return _shelf;
            _from = path;
            _shelf = Read(path) ?? Read(path + ".bak") ?? new CompanyShelf();
            return _shelf;
        }

        private static CompanyShelf Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var s = JsonUtility.FromJson<CompanyShelf>(File.ReadAllText(path));
                if (s == null) return null;
                s.Repair();
                return s;
            }
            catch (Exception e) { Debug.LogWarning("Shelf not read: " + e.Message); return null; }
        }

        /// <summary>Puts the company's best phone on the shelf (it replaces the company's entry). Nothing for a company without a launch, or in practice.</summary>
        public static void Put(Game g)
        {
            if (g == null || Session.InPractice) return;
            try
            {
                var e = g.ShelfEntry();
                if (e == null) return;
                var s = Load();
                if (!s.Put(e)) return;
                string path = FilePath, tmp = path + ".tmp";
                Directory.CreateDirectory(ResumeState.Folder);
                File.WriteAllText(tmp, JsonUtility.ToJson(s));
                Session.Promote(tmp, path);
            }
            catch (Exception ex) { Debug.LogWarning("Shelf not saved: " + ex.Message); }
        }
    }
}
