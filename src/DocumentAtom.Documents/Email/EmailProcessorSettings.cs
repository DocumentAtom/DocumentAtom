namespace DocumentAtom.Documents.Email
{
    using System;
    using DocumentAtom.Core;

    /// <summary>
    /// Settings for email processor.
    /// </summary>
    public class EmailProcessorSettings : ProcessorSettingsBase
    {
        #region Public-Members

        /// <summary>
        /// Enable or disable hierarchical structure building.
        /// When true, the atoms from each attachment are children of the atom that represents the attachment, and HTML bodies are organized by heading.
        /// When false, atoms are returned as a flat list.
        /// Default is true.
        /// </summary>
        public bool BuildHierarchy { get; set; } = true;

        /// <summary>
        /// Enable or disable attachment processing.
        /// When false, attachments are listed but their content is not extracted.
        /// Default is true.
        /// </summary>
        public bool IncludeAttachments { get; set; } = true;

        /// <summary>
        /// Maximum nesting depth for attachments.
        /// A value of 1 processes the attachments of the message, but not the attachments of messages that are themselves attached.
        /// Default is 3.  Minimum is 0, which processes no attachments.  Maximum is 10.
        /// </summary>
        public int MaxAttachmentDepth
        {
            get
            {
                return _MaxAttachmentDepth;
            }
            set
            {
                if (value < 0 || value > 10) throw new ArgumentOutOfRangeException(nameof(MaxAttachmentDepth));
                _MaxAttachmentDepth = value;
            }
        }

        /// <summary>
        /// Maximum number of attachments to process, including those in nested messages.
        /// Default is 100.  Minimum is 0, which processes no attachments.
        /// </summary>
        public int MaxAttachmentCount
        {
            get
            {
                return _MaxAttachmentCount;
            }
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(MaxAttachmentCount));
                _MaxAttachmentCount = value;
            }
        }

        /// <summary>
        /// Maximum total size, in bytes, of the attachments to process, including those in nested messages.
        /// Default is 104857600 (100MB).  Minimum is 0, which processes no attachments.
        /// The decompressed size of archive-based attachments is limited separately: their total cannot exceed MaxArchiveBytes.
        /// </summary>
        public long MaxAttachmentBytes
        {
            get
            {
                return _MaxAttachmentBytes;
            }
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(MaxAttachmentBytes));
                _MaxAttachmentBytes = value;
            }
        }

        #endregion

        #region Private-Members

        private int _MaxAttachmentDepth = 3;
        private int _MaxAttachmentCount = 100;
        private long _MaxAttachmentBytes = 104857600;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Settings for email processor.
        /// </summary>
        public EmailProcessorSettings()
        {

        }

        #endregion
    }
}
