namespace DocumentAtom.Documents.OpenDocument
{
    /// <summary>
    /// Settings for OpenDocument presentation (.odp) processor.
    /// </summary>
    public class OdpProcessorSettings : OpenDocumentProcessorSettings
    {
        #region Public-Members

        /// <summary>
        /// Enable or disable extraction of speaker notes.
        /// When true, the notes for each slide are returned after the content of the slide, with the page number of the slide
        /// and with Origin set to Notes.
        /// Default is true.
        /// </summary>
        public bool IncludeSpeakerNotes { get; set; } = true;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Settings for OpenDocument presentation (.odp) processor.
        /// </summary>
        public OdpProcessorSettings()
        {

        }

        #endregion
    }
}
