namespace DocumentAtom.Core.Metadata
{
    using System;
    using System.Collections.Generic;
    using DocumentAtom.Core.TypeDetection;

    /// <summary>
    /// Document-level metadata.
    /// Properties other than <see cref="Type"/> and <see cref="Properties"/> are null when the document does not supply them.
    /// </summary>
    public class DocumentMetadata
    {
        #region Public-Members

        /// <summary>
        /// Detected document type.  Never null.
        /// </summary>
        public TypeResult Type
        {
            get
            {
                return _Type;
            }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(Type));
                _Type = value;
            }
        }

        /// <summary>
        /// Title.  For email messages, the subject.
        /// </summary>
        public string? Title { get; set; } = null;

        /// <summary>
        /// Author.  For email messages, the sender.
        /// </summary>
        public string? Author { get; set; } = null;

        /// <summary>
        /// Person that most recently modified the document.
        /// </summary>
        public string? LastModifiedBy { get; set; } = null;

        /// <summary>
        /// Subject.
        /// </summary>
        public string? Subject { get; set; } = null;

        /// <summary>
        /// Description or comments.
        /// </summary>
        public string? Description { get; set; } = null;

        /// <summary>
        /// Keywords.
        /// </summary>
        public string? Keywords { get; set; } = null;

        /// <summary>
        /// Language.
        /// </summary>
        public string? Language { get; set; } = null;

        /// <summary>
        /// Application that created the document.
        /// </summary>
        public string? Application { get; set; } = null;

        /// <summary>
        /// Creation time, in UTC where the document states a time zone.  For email messages, the time the message was sent.
        /// </summary>
        public DateTime? Created { get; set; } = null;

        /// <summary>
        /// Modification time, in UTC where the document states a time zone.
        /// </summary>
        public DateTime? Modified { get; set; } = null;

        /// <summary>
        /// All metadata found in the document, using the names the document format uses.  Never null.
        /// </summary>
        public Dictionary<string, string> Properties
        {
            get
            {
                return _Properties;
            }
            set
            {
                if (value == null) value = new Dictionary<string, string>();
                _Properties = value;
            }
        }

        #endregion

        #region Private-Members

        private TypeResult _Type = new TypeResult();
        private Dictionary<string, string> _Properties = new Dictionary<string, string>();

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Document-level metadata.
        /// </summary>
        public DocumentMetadata()
        {

        }

        #endregion
    }
}
