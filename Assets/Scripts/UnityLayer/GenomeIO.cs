using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using DigitalTrees.Sim;
using UnityEngine;

namespace DigitalTrees.View
{
    /// §22: SavedGenoms/<имя>.json в Application.persistentDataPath. Схема 2: genome — 16 строк, в каждой 10 чисел через пробел.
    public static class GenomeIO
    {
        public const int SchemaVersion = 2, MaxName = 64;

        /// Необязательное поле source: только для удобства различения.
        [Serializable]
        public sealed class Source { public int treeId = -1; public int gene; public string kind = ""; }

        [Serializable]
        public sealed class GenomeFile
        {
            public int schema = SchemaVersion;
            public string name = "";
            public string savedAt = "";
            public Source source = new Source();
            public string[] genome;
        }

        public static string Dir { get { return Path.Combine(Application.persistentDataPath, "SavedGenoms"); } }
        public static string PathOf(string name) { return Path.Combine(Dir, name + ".json"); }

        /// Латиница, цифры, '-' и '_', 1–64 символа.
        public static bool ValidName(string n)
        {
            if (string.IsNullOrEmpty(n) || n.Length > MaxName) return false;
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        public static string ToJson(string name, Genome g, Source src)
        {
            var f = new GenomeFile
            {
                name = name,
                savedAt = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                source = src ?? new Source(),
                genome = new string[Genome.Rows]
            };
            var cells = new string[Genome.Cols];
            for (int r = 0; r < Genome.Rows; r++)
            {
                for (int c = 0; c < Genome.Cols; c++) cells[c] = g.D[r * Genome.Cols + c].ToString(CultureInfo.InvariantCulture);
                f.genome[r] = string.Join(" ", cells);
            }
            return JsonUtility.ToJson(f, true);
        }

        /// Имя, под которым файл будет записан: занятое получает суффикс -2, -3 (молча не перезаписываем).
        public static string UniqueName(string name)
        {
            string r = name; int n = 2;
            while (File.Exists(PathOf(r))) r = name + "-" + n++;
            return r;
        }

        public static bool Save(string name, Genome g, Source src, out string savedName, out string error)
        {
            savedName = null; error = null;
            if (!ValidName(name)) { error = "Имя: латиница, цифры, - и _, от 1 до 64 символов"; return false; }
            try
            {
                Directory.CreateDirectory(Dir);
                string final = UniqueName(name);
                File.WriteAllText(PathOf(final), ToJson(final, g, src));
                savedName = final;
                return true;
            }
            catch (Exception e) { error = "Не удалось записать файл: " + e.Message; return false; }
        }

        /// Удаляет файл SavedGenoms/<name>.json. Файла уже нет: считается успехом.
        public static bool Delete(string name, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name)) { error = "Некорректное имя файла"; return false; }
            try
            {
                string p = PathOf(name);
                if (File.Exists(p)) File.Delete(p);
                return true;
            }
            catch (Exception e) { error = "Не удалось удалить файл: " + e.Message; return false; }
        }

        /// Имена файлов без расширения, по алфавиту.
        public static List<string> List()
        {
            var r = new List<string>();
            try
            {
                if (!Directory.Exists(Dir)) return r;
                foreach (string p in Directory.GetFiles(Dir, "*.json")) r.Add(Path.GetFileNameWithoutExtension(p));
                r.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("SavedGenoms: " + e.Message); }
            return r;
        }

        public static bool TryLoad(string name, out Genome g, out GenomeFile meta, out string error)
        {
            g = null; meta = null; error = null;
            string json;
            try { json = File.ReadAllText(PathOf(name)); }
            catch (Exception e) { error = "Не удалось прочитать файл: " + e.Message; return false; }
            return TryParse(json, out g, out meta, out error);
        }

        /// Разбор и проверка: схема, ровно Genome.Size чисел, каждое в диапазоне своего поля (§6.1).
        public static bool TryParse(string json, out Genome g, out GenomeFile meta, out string error)
        {
            g = null; meta = null; error = null;
            GenomeFile f;
            try { f = JsonUtility.FromJson<GenomeFile>(json); }
            catch (Exception e) { error = "Некорректный JSON: " + e.Message; return false; }
            if (f == null) { error = "Пустой файл"; return false; }
            if (f.schema != SchemaVersion) { error = "Схема " + f.schema + " не поддерживается (нужна " + SchemaVersion + ")"; return false; }
            if (f.genome == null || f.genome.Length != Genome.Rows) { error = "Поле genome: нужно ровно " + Genome.Rows + " строк"; return false; }
            var d = new byte[Genome.Size];
            for (int row = 0; row < Genome.Rows; row++)
            {
                string line = f.genome[row];
                string[] parts = line == null ? new string[0] : line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != Genome.Cols)
                {
                    error = "genome[" + row + "]: нужно ровно " + Genome.Cols + " чисел через пробел, найдено " + parts.Length;
                    return false;
                }
                for (int col = 0; col < Genome.Cols; col++)
                {
                    int v, max = Genome.FieldMax[col];
                    if (!int.TryParse(parts[col], NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                    {
                        error = "genome[" + row + "], поле " + col + ": «" + parts[col] + "» не число";
                        return false;
                    }
                    if (v < 0 || v > max)
                    {
                        error = "genome[" + row + "], поле " + col + " = " + v + ": допустимо 0.." + max;
                        return false;
                    }
                    d[row * Genome.Cols + col] = (byte)v;
                }
            }
            g = new Genome(d); meta = f;
            return true;
        }

        /// Открыть папку SavedGenoms в проводнике ОС.
        public static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Dir);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                Process.Start("explorer.exe", "\"" + Dir.Replace('/', '\\') + "\"");
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
                Process.Start("open", "\"" + Dir + "\"");
#else
                Application.OpenURL("file://" + Dir);
#endif
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("OpenFolder: " + e.Message); }
        }
    }
}