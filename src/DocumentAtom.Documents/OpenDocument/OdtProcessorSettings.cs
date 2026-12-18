namespace DocumentAtom.Documents.OpenDocument
{
    /// <summary>
    /// Settings for OpenDocument text (.odt) processor.
    /// </summary>
    public class OdtProcessorSettings : OpenDocumentProcessorSettings
    {
        #region Public-Members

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

        #region Constructors-and-Factories

        /// <summary>
        /// Settings for OpenDocument text (.odt) processor.
        /// </summary>
        public OdtProcessorSettings()
        {

        }

        #endregion
    }
}
