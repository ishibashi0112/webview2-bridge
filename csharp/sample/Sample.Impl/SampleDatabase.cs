using System;
using System.Collections.Generic;
using System.Linq;
using Sample.Contract;

namespace Sample.Impl
{
    /// <summary>
    /// DB の代わり。メモリ上に持つので、exe を閉じると元に戻る。
    /// 画面からの呼び出しは同時に来ることがあるため lock で守る（本物の DB なら不要）。
    /// </summary>
    public sealed class SampleDatabase
    {
        private readonly object _lock = new object();
        private readonly List<Part> _parts = SampleParts();

        private readonly List<LoginUser> _users = new List<LoginUser>
        {
            new LoginUser("1001", "山田 太郎"),
            new LoginUser("1002", "佐藤 花子"),
        };

        public LoginUser? FindUser(string id) => _users.FirstOrDefault(u => u.Id == id);

        public List<Part> Parts()
        {
            lock (_lock) return _parts.Select(Copy).ToList();
        }

        /// <returns>変更後の部品。品番が無ければ null</returns>
        public Part? UpdatePart(string partNo, Action<Part> change)
        {
            lock (_lock)
            {
                var part = _parts.FirstOrDefault(p => p.PartNo == partNo);
                if (part == null) return null;
                change(part);
                return Copy(part);
            }
        }

        private static Part Copy(Part p) => new Part
        {
            PartNo = p.PartNo,
            Name = p.Name,
            Qty = p.Qty,
            UnitPrice = p.UnitPrice,
            Status = p.Status,
            Note = p.Note,
            UpdatedAt = p.UpdatedAt,
            UpdatedBy = p.UpdatedBy,
        };

        private static List<Part> SampleParts()
        {
            Part New(string partNo, string name, int qty, decimal unitPrice, string? note = null) => new Part
            {
                PartNo = partNo,
                Name = name,
                Qty = qty,
                UnitPrice = unitPrice,
                Status = PartsApi.StatusOf(qty),
                Note = note,
                UpdatedAt = new DateTime(2026, 12, 1, 9, 0, 0),
                UpdatedBy = "佐藤 花子",
            };
            return new List<Part>
            {
                New("BR-6204", "深溝玉軸受 6204", 128, 480m),
                New("BR-6305", "深溝玉軸受 6305", 14, 920.5m, "次回入荷 1 月中旬"),
                New("BT-M08-25", "六角ボルト M8×25", 2400, 12.8m),
                New("GS-P40", "O リング P40", 0, 65m, "代替品 P40-V あり"),
                New("SP-2230", "圧縮ばね 22×30", 57, 210m),
                New("VL-15A", "ボールバルブ 15A", 9, 3480m),
            };
        }
    }
}
