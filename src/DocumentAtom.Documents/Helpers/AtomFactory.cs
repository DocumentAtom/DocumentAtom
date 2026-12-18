namespace DocumentAtom.Documents.Helpers
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Linq;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Core.Helpers;
    using SerializableDataTables;

    /// <summary>
    /// Creates atoms with their length and hashes populated.
    /// </summary>
    internal static class AtomFactory
    {
        #region Public-Methods

        /// <summary>
        /// Create a text atom.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="origin">Origin, if any.</param>
        /// <returns>Atom.</returns>
        public static Atom FromText(string text, AtomOriginEnum? origin = null)
        {
            Atom atom = new Atom
            {
                Type = AtomTypeEnum.Text,
                Text = text,
                Origin = origin,
                Length = text.Length
            };

            SetHashes(atom, text);
            return atom;
        }

        /// <summary>
        /// Create a text atom whose content is a title, as presentation processors do for slide titles.
        /// </summary>
        /// <param name="title">Title.</param>
        /// <returns>Atom.</returns>
        public static Atom FromTitle(string title)
        {
            Atom atom = new Atom
            {
                Type = AtomTypeEnum.Text,
                Title = title,
                Length = title.Length
            };

            SetHashes(atom, title);
            return atom;
        }

        /// <summary>
        /// Create a text atom whose content is a subtitle, as presentation processors do for slide subtitles.
        /// </summary>
        /// <param name="subtitle">Subtitle.</param>
        /// <returns>Atom.</returns>
        public static Atom FromSubtitle(string subtitle)
        {
            Atom atom = new Atom
            {
                Type = AtomTypeEnum.Text,
                Subtitle = subtitle,
                Length = subtitle.Length
            };

            SetHashes(atom, subtitle);
            return atom;
        }

        /// <summary>
        /// Create a list atom.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <param name="ordered">True if the list is ordered.</param>
        /// <returns>Atom.</returns>
        public static Atom FromList(List<string> items, bool ordered)
        {
            Atom atom = new Atom
            {
                Type = AtomTypeEnum.List,
                MD5Hash = HashHelper.MD5Hash(items),
                SHA1Hash = HashHelper.SHA1Hash(items),
                SHA256Hash = HashHelper.SHA256Hash(items),
                Length = items.Sum(s => s.Length)
            };

            if (ordered) atom.OrderedList = items;
            else atom.UnorderedList = items;
            return atom;
        }

        /// <summary>
        /// Create a table atom.
        /// </summary>
        /// <param name="rows">Rows.  Rows can have differing lengths.</param>
        /// <param name="firstRowIsHeader">True if the first row supplies the column names.</param>
        /// <returns>Atom.</returns>
        public static Atom FromTable(List<List<string>> rows, bool firstRowIsHeader)
        {
            DataTable dt = ToDataTable(rows, firstRowIsHeader);

            return new Atom
            {
                Type = AtomTypeEnum.Table,
                Table = SerializableDataTable.FromDataTable(dt),
                Rows = dt.Rows.Count,
                Columns = dt.Columns.Count,
                MD5Hash = HashHelper.MD5Hash(dt),
                SHA1Hash = HashHelper.SHA1Hash(dt),
                SHA256Hash = HashHelper.SHA256Hash(dt),
                Length = DataTableHelper.GetLength(dt)
            };
        }

        /// <summary>
        /// Create a binary atom.
        /// </summary>
        /// <param name="data">Data.</param>
        /// <returns>Atom.</returns>
        public static Atom FromBinary(byte[] data)
        {
            return new Atom
            {
                Type = AtomTypeEnum.Binary,
                Binary = data,
                MD5Hash = HashHelper.MD5Hash(data),
                SHA1Hash = HashHelper.SHA1Hash(data),
                SHA256Hash = HashHelper.SHA256Hash(data),
                Length = data.Length
            };
        }

        #endregion

        #region Private-Methods

        private static void SetHashes(Atom atom, string text)
        {
            atom.MD5Hash = HashHelper.MD5Hash(text);
            atom.SHA1Hash = HashHelper.SHA1Hash(text);
            atom.SHA256Hash = HashHelper.SHA256Hash(text);
        }

        private static DataTable ToDataTable(List<List<string>> rows, bool firstRowIsHeader)
        {
            DataTable dt = new DataTable();
            int width = rows.Count > 0 ? rows.Max(r => r.Count) : 0;

            // DataTable column names are not case sensitive
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < width; i++)
            {
                string name = firstRowIsHeader && i < rows[0].Count ? rows[0][i] : String.Empty;
                if (String.IsNullOrWhiteSpace(name)) name = "Column" + (i + 1);

                string unique = name;
                int suffix = 2;
                while (!names.Add(unique)) unique = name + "_" + suffix++;
                dt.Columns.Add(unique);
            }

            foreach (List<string> row in firstRowIsHeader ? rows.Skip(1) : rows)
            {
                DataRow dataRow = dt.NewRow();
                for (int i = 0; i < width; i++) dataRow[i] = i < row.Count ? row[i] : String.Empty;
                dt.Rows.Add(dataRow);
            }

            return dt;
        }

        #endregion
    }
}
