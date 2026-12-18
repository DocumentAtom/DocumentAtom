namespace DocumentAtom.Documents.OpenDocument
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Xml.Linq;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Documents.Helpers;

    /// <summary>
    /// Converts OpenDocument content to atoms in reading order.
    /// </summary>
    internal sealed class OpenDocumentContentReader
    {
        #region Public-Members

        /// <summary>
        /// Body atoms, in reading order.
        /// </summary>
        public List<Atom> Atoms { get; } = new List<Atom>();

        /// <summary>
        /// Comments, footnotes, and endnotes, in the order in which they are referenced.
        /// </summary>
        public List<Atom> Annotations { get; } = new List<Atom>();

        /// <summary>
        /// Page number to assign to atoms, if any.
        /// </summary>
        public int? PageNumber { get; set; } = null;

        #endregion

        #region Private-Members

        private readonly OpenDocumentPackage _Package;
        private readonly int _MaxTableCells;

        // Found while reading text, and handled once the atom that contains that text exists
        private List<Atom> _PendingAnnotations = new List<Atom>();
        private List<XElement> _PendingDrawings = new List<XElement>();

        private readonly Dictionary<string, Atom> _OpenComments = new Dictionary<string, Atom>();
        private readonly Dictionary<string, StringBuilder> _OpenCommentText = new Dictionary<string, StringBuilder>();

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="package">Package.</param>
        /// <param name="maxTableCells">Maximum number of cells in the tables of the document.</param>
        public OpenDocumentContentReader(OpenDocumentPackage package, int maxTableCells)
        {
            _Package = package;
            _MaxTableCells = maxTableCells;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read the block-level content of an element.
        /// </summary>
        /// <param name="container">Element.</param>
        public void ReadBlocks(XElement container)
        {
            foreach (XElement element in container.Elements()) ReadBlock(element);
        }

        /// <summary>
        /// Read a shape, picture, table, or group from a drawing.
        /// </summary>
        /// <param name="drawing">Element.</param>
        public void ReadDrawing(XElement drawing)
        {
            if (drawing.Name != OpenDocumentNames.Draw + "frame")
            {
                // Groups and links contain drawings; shapes contain paragraphs
                ReadBlocks(drawing);
                return;
            }

            // The children of a frame are alternative renditions of the same content, best first
            foreach (XElement child in drawing.Elements())
            {
                if (child.Name == OpenDocumentNames.Draw + "text-box")
                {
                    ReadBlocks(child);
                    return;
                }
                else if (child.Name == OpenDocumentNames.Table + "table")
                {
                    ReadBlock(child);
                    return;
                }
                else if (child.Name == OpenDocumentNames.Draw + "image")
                {
                    byte[]? data = _Package.ReadPicture(child.Attribute(OpenDocumentNames.XLink + "href")?.Value);
                    if (data == null) continue;

                    AddAtom(AtomFactory.FromBinary(data));
                    return;
                }
            }
        }

        /// <summary>
        /// Read the text of an element, with one line per paragraph.
        /// </summary>
        /// <param name="container">Element.</param>
        /// <returns>Text.</returns>
        public string ReadText(XElement container)
        {
            List<string> lines = new List<string>();
            ReadLines(container, lines);
            return String.Join("\n", lines);
        }

        /// <summary>
        /// Read the cells of a table.
        /// Repeated cells and rows are expanded, trailing empty cells are removed, and optionally empty rows are removed.
        /// </summary>
        /// <param name="table">Table element.</param>
        /// <param name="skipEmptyRows">True to remove empty rows.</param>
        /// <param name="rowNumbers">Receives the one-based row number of each row that is returned.</param>
        /// <returns>Rows.</returns>
        /// <exception cref="InvalidDataException">Thrown when the table exceeds the cell limit.</exception>
        public List<List<string>> ReadTable(XElement table, bool skipEmptyRows, List<int> rowNumbers)
        {
            List<List<string>> rows = new List<List<string>>();
            long cells = 0;
            int rowNumber = 1;

            foreach (XElement row in FindRows(table))
            {
                List<string> values = new List<string>();
                int repeat = GetRepeat(row, "number-rows-repeated");
                int emptyCells = 0;

                foreach (XElement cell in row.Elements())
                {
                    bool covered = cell.Name == OpenDocumentNames.Table + "covered-table-cell";
                    if (!covered && cell.Name != OpenDocumentNames.Table + "table-cell") continue;

                    int annotations = _PendingAnnotations.Count;
                    string value = covered ? String.Empty : ReadCell(cell);
                    int cellRepeat = GetRepeat(cell, "number-columns-repeated");

                    foreach (Atom annotation in _PendingAnnotations.Skip(annotations))
                    {
                        annotation.CellIdentifier = GetColumnName(values.Count + emptyCells) + rowNumber;
                        if (annotation.ReferenceText == null && value.Length > 0) annotation.ReferenceText = value;
                    }

                    // Empty cells count only if a value follows them
                    if (value.Length == 0)
                    {
                        emptyCells = (int)Math.Min((long)emptyCells + cellRepeat, _MaxTableCells);
                        continue;
                    }

                    if ((long)values.Count + emptyCells + cellRepeat > _MaxTableCells) throw TableTooLarge();
                    values.AddRange(Enumerable.Repeat(String.Empty, emptyCells));
                    values.AddRange(Enumerable.Repeat(value, cellRepeat));
                    emptyCells = 0;
                }

                if (values.Count > 0 || !skipEmptyRows)
                {
                    // Runs of empty rows are kept as a single row
                    int count = values.Count > 0 ? repeat : 1;
                    cells += (long)Math.Max(1, values.Count) * count;
                    if (cells > _MaxTableCells) throw TableTooLarge();

                    for (int i = 0; i < count; i++)
                    {
                        rows.Add(values);
                        rowNumbers.Add(rowNumber + i);
                    }
                }

                rowNumber = (int)Math.Min((long)rowNumber + repeat, Int32.MaxValue);
            }

            // Short rows are padded to the width of the table, so the limit applies to the whole rectangle
            if (rows.Count > 0) _Package.CellsRead += (long)rows.Count * rows.Max(r => r.Count);
            if (_Package.CellsRead > _MaxTableCells) throw TableTooLarge();
            return rows;
        }

        /// <summary>
        /// Add an atom, along with the annotations and drawings found while reading its text.
        /// </summary>
        /// <param name="atom">Atom, or null if the text was empty.</param>
        public void AddAtom(Atom? atom)
        {
            List<Atom> annotations = _PendingAnnotations;
            List<XElement> drawings = _PendingDrawings;
            _PendingAnnotations = new List<Atom>();
            _PendingDrawings = new List<XElement>();

            if (atom != null)
            {
                atom.PageNumber = PageNumber;
                Atoms.Add(atom);
            }

            foreach (Atom annotation in annotations)
            {
                annotation.PageNumber = PageNumber;
                annotation.ReferenceGUID = atom?.GUID;
                Annotations.Add(annotation);
            }

            foreach (XElement drawing in drawings) ReadDrawing(drawing);
        }

        /// <summary>
        /// Get the name of a spreadsheet column.
        /// </summary>
        /// <param name="index">Zero-based column index.</param>
        /// <returns>Column name, such as A or AB.</returns>
        public static string GetColumnName(int index)
        {
            string name = String.Empty;
            for (long i = (long)index + 1; i > 0; i = (i - 1) / 26) name = (char)('A' + ((i - 1) % 26)) + name;
            return name;
        }

        #endregion

        #region Private-Methods

        private void ReadBlock(XElement element)
        {
            if (element.Name == OpenDocumentNames.Text + "h")
            {
                AddParagraph(element, GetHeadingLevel(element));
            }
            else if (element.Name == OpenDocumentNames.Text + "p")
            {
                AddParagraph(element, _Package.GetStyleHeadingLevel(element.Attribute(OpenDocumentNames.Text + "style-name")?.Value));
            }
            else if (element.Name == OpenDocumentNames.Text + "list")
            {
                // Numbered headings are stored as list items
                if (element.Descendants(OpenDocumentNames.Text + "h").Any())
                {
                    foreach (XElement item in element.Elements()) ReadBlocks(item);
                    return;
                }

                List<string> items = new List<string>();
                ReadListItems(element, items);
                bool ordered = _Package.IsOrderedListStyle(element.Attribute(OpenDocumentNames.Text + "style-name")?.Value);
                AddAtom(items.Count > 0 ? AtomFactory.FromList(items, ordered) : null);
            }
            else if (element.Name == OpenDocumentNames.Table + "table")
            {
                List<List<string>> rows = ReadTable(element, false, new List<int>());
                AddAtom(rows.Any(r => r.Count > 0) ? AtomFactory.FromTable(rows, true) : null);
            }
            else if (element.Name == OpenDocumentNames.Draw + "frame")
            {
                ReadDrawing(element);
            }
            else if (element.Name == OpenDocumentNames.Office + "annotation")
            {
                ReadComment(element);
                AddAtom(null);
            }
            else if (IsContent(element))
            {
                ReadBlocks(element);
            }
        }

        private void AddParagraph(XElement paragraph, int? headingLevel)
        {
            string text = ReadParagraph(paragraph);
            Atom? atom = text.Length > 0 ? AtomFactory.FromText(text) : null;
            if (atom != null) atom.HeaderLevel = headingLevel;
            AddAtom(atom);
        }

        private static int GetHeadingLevel(XElement heading)
        {
            string? value = heading.Attribute(OpenDocumentNames.Text + "outline-level")?.Value;
            return Int32.TryParse(value, out int level) && level > 0 ? level : 1;
        }

        private static bool IsContent(XElement element)
        {
            // Deleted text and form definitions are stored in the body but are not part of the visible document
            return element.Name != OpenDocumentNames.Text + "tracked-changes"
                && element.Name != OpenDocumentNames.Office + "forms"
                && element.Name.LocalName != "event-listeners";
        }

        private void ReadListItems(XElement list, List<string> items)
        {
            foreach (XElement item in list.Elements())
            {
                List<string> lines = new List<string>();

                foreach (XElement child in item.Elements())
                {
                    if (child.Name == OpenDocumentNames.Text + "list")
                    {
                        if (lines.Count > 0) items.Add(String.Join("\n", lines));
                        lines.Clear();
                        ReadListItems(child, items);
                    }
                    else
                    {
                        ReadLine(child, lines);
                    }
                }

                if (lines.Count > 0) items.Add(String.Join("\n", lines));
            }
        }

        private void ReadLines(XElement container, List<string> lines)
        {
            foreach (XElement element in container.Elements()) ReadLine(element, lines);
        }

        private void ReadLine(XElement element, List<string> lines)
        {
            if (element.Name == OpenDocumentNames.Text + "p" || element.Name == OpenDocumentNames.Text + "h")
            {
                string text = ReadParagraph(element);
                if (text.Length > 0) lines.Add(text);
            }
            else if (element.Name == OpenDocumentNames.Office + "annotation")
            {
                ReadComment(element);
            }
            else if (element.Name.Namespace == OpenDocumentNames.Draw)
            {
                _PendingDrawings.Add(element);
            }
            else if (IsContent(element))
            {
                ReadLines(element, lines);
            }
        }

        private string ReadParagraph(XElement paragraph)
        {
            int annotations = _PendingAnnotations.Count;
            StringBuilder sb = new StringBuilder();
            ReadInline(paragraph, sb);
            string text = sb.ToString().Trim();

            foreach (Atom annotation in _PendingAnnotations.Skip(annotations))
            {
                if (annotation.Origin != AtomOriginEnum.Comment && text.Length > 0) annotation.ReferenceText = text;
            }

            foreach (StringBuilder comment in _OpenCommentText.Values) comment.Append('\n');
            return text;
        }

        private void ReadInline(XElement parent, StringBuilder sb)
        {
            foreach (XNode node in parent.Nodes())
            {
                if (node is XText text)
                {
                    AppendCollapsed(sb, text.Value);
                }
                else if (node is XElement element)
                {
                    if (element.Name == OpenDocumentNames.Text + "s")
                    {
                        int count = Int32.TryParse(element.Attribute(OpenDocumentNames.Text + "c")?.Value, out int value) ? value : 1;
                        Append(sb, new string(' ', Math.Clamp(count, 1, 1000)));
                    }
                    else if (element.Name == OpenDocumentNames.Text + "tab")
                    {
                        Append(sb, "\t");
                    }
                    else if (element.Name == OpenDocumentNames.Text + "line-break")
                    {
                        Append(sb, "\n");
                    }
                    else if (element.Name == OpenDocumentNames.Text + "note")
                    {
                        ReadNote(element);
                    }
                    else if (element.Name == OpenDocumentNames.Office + "annotation")
                    {
                        ReadComment(element);
                    }
                    else if (element.Name == OpenDocumentNames.Office + "annotation-end")
                    {
                        CloseComment(element.Attribute(OpenDocumentNames.Office + "name")?.Value);
                    }
                    else if (element.Name.Namespace == OpenDocumentNames.Draw && element.Name.LocalName != "a")
                    {
                        _PendingDrawings.Add(element);
                    }
                    else if (IsContent(element) && element.Name.LocalName != "ruby-text")
                    {
                        ReadInline(element, sb);
                    }
                }
            }
        }

        private void AppendCollapsed(StringBuilder sb, string text)
        {
            // Line breaks and indentation in the XML are equivalent to a single space
            StringBuilder collapsed = new StringBuilder(text.Length);
            bool space = sb.Length == 0 || Char.IsWhiteSpace(sb[sb.Length - 1]);

            foreach (char c in text)
            {
                bool isSpace = c == ' ' || c == '\t' || c == '\r' || c == '\n';
                if (!isSpace) collapsed.Append(c);
                else if (!space) collapsed.Append(' ');
                space = isSpace;
            }

            Append(sb, collapsed.ToString());
        }

        private void Append(StringBuilder sb, string text)
        {
            sb.Append(text);
            foreach (StringBuilder comment in _OpenCommentText.Values) comment.Append(text);
        }

        private void ReadNote(XElement note)
        {
            XElement? body = note.Element(OpenDocumentNames.Text + "note-body");
            if (body == null) return;

            string text = ReadDetached(body);
            if (text.Length == 0) return;

            bool endnote = note.Attribute(OpenDocumentNames.Text + "note-class")?.Value == "endnote";
            _PendingAnnotations.Add(AtomFactory.FromText(text, endnote ? AtomOriginEnum.Endnote : AtomOriginEnum.Footnote));
        }

        private void ReadComment(XElement annotation)
        {
            string text = ReadDetached(annotation);
            if (text.Length == 0) return;

            Atom atom = AtomFactory.FromText(text, AtomOriginEnum.Comment);
            string? author = annotation.Element(OpenDocumentNames.DublinCore + "creator")?.Value;
            if (!String.IsNullOrWhiteSpace(author)) atom.Author = author;
            atom.Created = DocumentDate.Parse(annotation.Element(OpenDocumentNames.DublinCore + "date")?.Value);
            _PendingAnnotations.Add(atom);

            // A name means that the comment applies to a range that ends at the matching annotation-end element
            string? name = annotation.Attribute(OpenDocumentNames.Office + "name")?.Value;
            if (name != null && _OpenComments.TryAdd(name, atom)) _OpenCommentText[name] = new StringBuilder();
        }

        private void CloseComment(string? name)
        {
            if (name == null || !_OpenComments.Remove(name, out Atom? atom)) return;
            _OpenCommentText.Remove(name, out StringBuilder? sb);

            string text = sb!.ToString().Trim();
            if (text.Length > 0) atom.ReferenceText = text;
        }

        private string ReadDetached(XElement container)
        {
            // The text of a note or comment is not part of the text that surrounds it
            OpenDocumentContentReader reader = new OpenDocumentContentReader(_Package, _MaxTableCells);
            return reader.ReadText(container);
        }

        private string ReadCell(XElement cell)
        {
            string text = ReadText(cell);

            // Prefer the stored value, which formatting can round, over the text that is displayed
            string? type = cell.Attribute(OpenDocumentNames.Office + "value-type")?.Value;
            string? value = null;
            if (type == "float" || type == "percentage" || type == "currency") value = cell.Attribute(OpenDocumentNames.Office + "value")?.Value;
            else if (type == "date") value = cell.Attribute(OpenDocumentNames.Office + "date-value")?.Value;

            return String.IsNullOrEmpty(value) ? text : value;
        }

        private static IEnumerable<XElement> FindRows(XElement parent)
        {
            foreach (XElement element in parent.Elements())
            {
                if (element.Name == OpenDocumentNames.Table + "table-row")
                {
                    yield return element;
                }
                else if (element.Name == OpenDocumentNames.Table + "table-header-rows"
                    || element.Name == OpenDocumentNames.Table + "table-rows"
                    || element.Name == OpenDocumentNames.Table + "table-row-group")
                {
                    foreach (XElement row in FindRows(element)) yield return row;
                }
            }
        }

        private static int GetRepeat(XElement element, string attribute)
        {
            return Int32.TryParse(element.Attribute(OpenDocumentNames.Table + attribute)?.Value, out int value) && value > 0 ? value : 1;
        }

        private InvalidDataException TableTooLarge()
        {
            return new InvalidDataException("The tables in the document contain more than " + _MaxTableCells + " cells.");
        }

        #endregion
    }
}
