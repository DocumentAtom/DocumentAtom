namespace DocumentAtom.Documents.OpenDocument
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Xml.Linq;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Documents.Excel;
    using DocumentAtom.Documents.Helpers;
    using DocumentAtom.Documents.Image;

    /// <summary>
    /// Create atoms from OpenDocument spreadsheet (.ods) documents.
    /// Each sheet is returned as a table, with the sheet number as the page number, followed by its images and comments.
    /// </summary>
    public class OdsProcessor : OpenDocumentProcessorBase
    {
        #region Public-Members

        /// <summary>
        /// Ods processor settings.
        /// </summary>
        public new OdsProcessorSettings Settings
        {
            get
            {
                return _Settings;
            }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(Settings));
                _Settings = value;
                base.Settings = value;
            }
        }

        #endregion

        #region Private-Members

        private OdsProcessorSettings _Settings;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Create atoms from OpenDocument spreadsheet (.ods) documents.
        /// </summary>
        /// <param name="settings">Processor settings.  If null, default settings are used.</param>
        /// <param name="imageSettings">Image processor settings.  If null, text is not extracted from images.</param>
        public OdsProcessor(OdsProcessorSettings? settings = null, ImageProcessorSettings? imageSettings = null)
            : base(settings ?? new OdsProcessorSettings(), imageSettings)
        {
            Header = "[Ods] ";
            _Settings = (OdsProcessorSettings)base.Settings;
        }

        #endregion

        #region Private-Methods

        private protected override List<Atom> ReadAtoms(OpenDocumentPackage package)
        {
            List<Atom> ret = new List<Atom>();
            int sheetNumber = 1;

            foreach (XElement table in package.ReadBody("spreadsheet").Elements(OpenDocumentNames.Table + "table"))
            {
                OpenDocumentContentReader reader = new OpenDocumentContentReader(package, _Settings.MaxTableCells) { PageNumber = sheetNumber };
                List<int> rowNumbers = new List<int>();
                List<List<string>> rows = reader.ReadTable(table, true, rowNumbers);
                Atom? sheet = null;

                if (rows.Count > 0)
                {
                    sheet = AtomFactory.FromTable(rows, HasHeaderRow(table, rows));
                    sheet.CellIdentifier = "A" + rowNumbers[0] + ":" + OpenDocumentContentReader.GetColumnName(rows.Max(r => r.Count) - 1) + rowNumbers[rowNumbers.Count - 1];
                }

                reader.AddAtom(sheet);

                foreach (XElement shapes in table.Elements(OpenDocumentNames.Table + "shapes"))
                {
                    foreach (XElement shape in shapes.Elements()) reader.ReadDrawing(shape);
                }

                List<Atom> atoms = new List<Atom>(reader.Atoms);
                if (_Settings.IncludeComments) atoms.AddRange(reader.Annotations.Where(a => a.Origin == AtomOriginEnum.Comment));

                foreach (Atom atom in atoms) atom.SheetName = table.Attribute(OpenDocumentNames.Table + "name")?.Value;
                ret.AddRange(atoms);
                sheetNumber++;
            }

            return ret;
        }

        private protected override List<Atom> BuildHierarchy(List<Atom> atoms)
        {
            return AtomHierarchy.ByPage(atoms);
        }

        private static bool HasHeaderRow(XElement table, List<List<string>> rows)
        {
            if (rows.Count < 2) return false;
            if (table.Element(OpenDocumentNames.Table + "table-header-rows") != null) return true;

            // Use the same heuristics as for Excel workbooks
            List<DocumentFormat.OpenXml.Spreadsheet.Row> sample = new List<DocumentFormat.OpenXml.Spreadsheet.Row>();
            int sampleSize = 11;

            foreach (List<string> values in rows.Take(sampleSize))
            {
                DocumentFormat.OpenXml.Spreadsheet.Row row = new DocumentFormat.OpenXml.Spreadsheet.Row();
                for (int i = 0; i < values.Count; i++)
                {
                    row.AppendChild(new DocumentFormat.OpenXml.Spreadsheet.Cell
                    {
                        CellReference = OpenDocumentContentReader.GetColumnName(i) + (sample.Count + 1),
                        CellValue = new DocumentFormat.OpenXml.Spreadsheet.CellValue(values[i])
                    });
                }

                sample.Add(row);
            }

            using (HeaderRowDetector detector = new HeaderRowDetector(new XlsxProcessorSettings()))
            {
                return detector.Process(sample, null!).IsHeaderRow;
            }
        }
        #endregion
    }
}
