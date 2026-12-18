namespace DocumentAtom.Documents.Word
{
    using DocumentAtom.Core;

    /// <summary>
    /// Settings for Microsoft Word .docx processor.
    /// </summary>
    public class DocxProcessorSettings : ProcessorSettingsBase
    {
        #region Public-Members

        /// <summary>
        /// Enable or disable hierarchical structure building.
        /// When true, atoms will be organized in a tree structure based on heading styles (Heading 1, Heading 2, etc.).
        /// When false, atoms will be returned as a flat list.
        /// Default is true.
        /// </summary>
        public bool BuildHierarchy { get; set; } = true;

        /// <summary>
        /// Enable or disable extraction of comments.
        /// When true, comments are returned after the document body with Origin set to Comment.
        /// Default is true.
        /// </summary>
        public bool IncludeComments { get; set; } = true;

        /// <summary>
        /// Enable or disable extraction of footnotes.
        /// When true, footnotes are returned after the document body with Origin set to Footnote.
        /// Default is true.
        /// </summary>
        public bool IncludeFootnotes { get; set; } = true;

        /// <summary>
        /// Enable or disable extraction of endnotes.
        /// When true, endnotes are returned after the document body with Origin set to Endnote.
        /// Default is true.
        /// </summary>
        public bool IncludeEndnotes { get; set; } = true;

        #endregion

        #region Private-Members

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Settings for Microsoft Word .docx processor.
        /// </summary>
        public DocxProcessorSettings() 
        { 

        }

        #endregion

        #region Public-Methods

        #endregion

        #region Private-Methods

        #endregion
    }
}
