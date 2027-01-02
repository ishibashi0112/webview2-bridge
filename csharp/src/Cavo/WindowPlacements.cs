using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Cavo
{
    /// <summary>窓の位置と大きさ。最大化していたときも、元に戻したときの位置と大きさを入れる</summary>
    public sealed class WindowPlacement
    {
        public int Left { get; set; }
        public int Top { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Maximized { get; set; }
    }

    /// <summary>
    /// 閉じたときの窓の位置と大きさを、画面の名前ごとに覚える（%LOCALAPPDATA%\アプリ名\windows.json）。
    /// 無くても困らないものなので、読めない・書けないときは例外を投げず、覚えていないものとして扱う
    /// </summary>
    public sealed class WindowPlacements
    {
        /// <summary>窓を動かすのにつかむ所（タイトルバー）の高さと、見えていてほしい幅</summary>
        private const int TitleHeight = 30;
        private const int GrabWidth = 120;

        private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions { WriteIndented = true };

        private readonly string _file;

        public WindowPlacements(string file) => _file = file;

        public static WindowPlacements ForApp(string appName) =>
            new WindowPlacements(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appName, "windows.json"));

        /// <summary>覚えていなければ null</summary>
        public WindowPlacement? Find(string name) =>
            Read().TryGetValue(name, out var found) && found != null && found.Width > 0 && found.Height > 0 ? found : null;

        public void Save(string name, WindowPlacement placement)
        {
            var all = Read();
            all[name] = placement;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                File.WriteAllText(_file, JsonSerializer.Serialize(all, Indented));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Trace.TraceWarning($"[Cavo] 窓の位置を覚えられませんでした: {ex.Message}");
            }
        }

        /// <summary>
        /// 覚えた位置に出しても利用者がつかめるならそのまま、つかめないなら、いちばん近い画面の中に収めて返す。
        /// モニターを外した、解像度を下げた、などのときに、窓が見えない所に開くのを防ぐ
        /// </summary>
        /// <param name="workAreas">モニターごとの、タスクバーを除いた範囲。主のモニターを先頭にする</param>
        public static Rectangle Fit(Rectangle window, IReadOnlyList<Rectangle> workAreas)
        {
            if (workAreas.Count == 0) return window;

            var desktop = workAreas.Aggregate(Rectangle.Union);
            var title = new Rectangle(window.Left, window.Top, window.Width, TitleHeight);
            var canGrab = workAreas.Select(area => Rectangle.Intersect(area, title))
                .Any(seen => seen.Width >= Math.Min(GrabWidth, window.Width) && seen.Height >= TitleHeight / 2);
            if (canGrab && window.Width <= desktop.Width && window.Height <= desktop.Height) return window;

            var nearest = workAreas.OrderByDescending(area => Area(Rectangle.Intersect(area, window))).First();
            var width = Math.Min(window.Width, nearest.Width);
            var height = Math.Min(window.Height, nearest.Height);
            return new Rectangle(
                Math.Max(nearest.Left, Math.Min(window.Left, nearest.Right - width)),
                Math.Max(nearest.Top, Math.Min(window.Top, nearest.Bottom - height)),
                width,
                height);
        }

        private static long Area(Rectangle rectangle) => (long)rectangle.Width * rectangle.Height;

        private Dictionary<string, WindowPlacement> Read()
        {
            try
            {
                if (File.Exists(_file)) return JsonSerializer.Deserialize<Dictionary<string, WindowPlacement>>(File.ReadAllText(_file)) ?? new Dictionary<string, WindowPlacement>();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                Trace.TraceWarning($"[Cavo] 覚えた窓の位置を読めませんでした: {ex.Message}");
            }
            return new Dictionary<string, WindowPlacement>();
        }
    }
}
