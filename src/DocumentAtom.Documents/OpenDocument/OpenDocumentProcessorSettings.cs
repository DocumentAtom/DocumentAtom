namespace DocumentAtom.Documents.OpenDocument
{
    using System;
    using DocumentAtom.Core;

    /// <summary>
    /// Settings common to the OpenDocument processors.
    /// </summary>
    public abstract class OpenDocumentProcessorSettings : ProcessorSettingsBase
    {
        #region Public-Members

        /// <summary>
        /// Enable or disable hierarchical structure building.
        /// When true, atoms are organized in a tree structure: by heading for text documents, by sheet for spreadsheets, and by slide for presentations.
        /// When false, atoms are returned as a flat list.
        /// Default is true.
        /// </summary>
        public bool BuildHierarchy { get; set; } = true;

        /// <summary>
        /// Enable or disable extraction of comments.
        /// When true, comments are returned with Origin set to Comment.
        /// Default is true.
        /// </summary>
        public bool IncludeComments { get; set; } = true;

        /// <summary>
        /// Maximum number of cells in the tables and sheets of a document, in total.
        /// OpenDocument files can declare a very large table in a few bytes by repeating rows and columns; a document that exceeds the limit is rejected.
        /// Default is 5000000.  Minimum is 1.
        /// </summary>
        public int MaxTableCells
        {
            get
            {
                return _MaxTableCells;
            }
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException(nameof(MaxTableCells));
                _MaxTableCells = value;
            }
        }

        #endregion

        #region Private-Members

        private int _MaxTableCells = 5000000;

        #endregion
    }
}
