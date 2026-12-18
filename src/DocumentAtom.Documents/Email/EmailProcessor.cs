namespace DocumentAtom.Documents.Email
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Core.Ole;
    using DocumentAtom.Documents.Helpers;
    using DocumentAtom.Documents.Image;
    using DocumentAtom.Documents.RichText;
    using DocumentAtom.Text;

    /// <summary>
    /// Create atoms from email messages in Internet Message Format (.eml) and Microsoft Outlook format (.msg).
    /// The first atom has Type set to Meta and Origin set to MessageHeader, and describes the message, with one header field per line in its text.
    /// It is followed by the message body, with Origin set to Body, and then by one Meta atom for each attachment, with Origin set to Attachment.
    /// When an attachment is in a supported format, the atoms extracted from it are children of its atom.
    /// Otherwise, or when it exceeds a limit or cannot be read, the Subtitle of its atom states why it was not processed.
    /// </summary>
    public class EmailProcessor : ProcessorBase
    {
        #region Public-Members

        /// <summary>
        /// Email processor settings.
        /// </summary>
        public new EmailProcessorSettings Settings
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

        private EmailProcessorSettings _Settings;
        private readonly ImageProcessorSettings? _ImageProcessorSettings = null;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Create atoms from email messages.
        /// </summary>
        /// <param name="settings">Processor settings.  If null, default settings are used.</param>
        /// <param name="imageSettings">Image processor settings.  If null, text is not extracted from images.</param>
        public EmailProcessor(EmailProcessorSettings? settings = null, ImageProcessorSettings? imageSettings = null)
        {
            Header = "[Email] ";

            _Settings = settings ?? new EmailProcessorSettings();
            _ImageProcessorSettings = imageSettings;
            base.Settings = _Settings;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Extract atoms from a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <returns>Atoms.</returns>
        /// <exception cref="InvalidDataException">Thrown when the file is not an email message.</exception>
        public override IEnumerable<Atom> Extract(string filename)
        {
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));
            return ProcessMessage(Read(File.ReadAllBytes(filename)), new AttachmentBudget(_Settings), 0);
        }

        /// <summary>
        /// Retrieve metadata from a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <returns>Those of the following that the message has: Subject, From, To, Cc, Date, Message-ID, In-Reply-To, References.</returns>
        /// <exception cref="InvalidDataException">Thrown when the file is not an email message.</exception>
        public Dictionary<string, string> GetMetadata(string filename)
        {
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));
            return Read(File.ReadAllBytes(filename)).GetHeaders();
        }

        #endregion

        #region Private-Methods

        private static EmailContent Read(byte[] data)
        {
            return OleCompoundFile.HasSignature(data) ? MsgReader.Read(data) : EmlReader.Read(data);
        }

        private List<Atom> ProcessMessage(EmailContent message, AttachmentBudget budget, int depth)
        {
            List<Atom> ret = new List<Atom> { CreateHeaderAtom(message) };

            foreach (EmailBody body in message.Bodies)
            {
                List<Atom> atoms = ProcessBody(body);
                foreach (Atom atom in atoms) atom.Origin = AtomOriginEnum.Body;
                ret.AddRange(atoms);
            }

            for (int i = 0; i < ret.Count; i++) ret[i].Position = i;

            // Positions are assigned before nesting so that they reflect reading order
            int position = ret.Count;
            if (_Settings.BuildHierarchy) ret = AtomHierarchy.ByHeading(ret);

            foreach (EmailAttachment attachment in message.Attachments)
            {
                Atom container = AtomFactory.FromText(attachment.Name, AtomOriginEnum.Attachment);
                container.Type = AtomTypeEnum.Meta;
                container.Title = attachment.Name;
                container.SourceName = attachment.Name;
                container.Position = position++;
                ret.Add(container);

                foreach (Atom atom in ProcessAttachment(attachment, container, budget, depth + 1))
                {
                    if (_Settings.BuildHierarchy)
                    {
                        AtomHierarchy.AddChild(container, atom);
                    }
                    else
                    {
                        atom.Position = position++;
                        ret.Add(atom);
                    }
                }
            }

            return ret;
        }

        private static Atom CreateHeaderAtom(EmailContent message)
        {
            Dictionary<string, string> headers = message.GetHeaders();
            Atom atom = AtomFactory.FromText(String.Join("\n", headers.Select(h => h.Key + ": " + h.Value)), AtomOriginEnum.MessageHeader);
            atom.Type = AtomTypeEnum.Meta;
            if (headers.TryGetValue("Subject", out string? subject)) atom.Title = subject;
            if (headers.TryGetValue("From", out string? from)) atom.Author = from;
            atom.Created = message.Date?.UtcDateTime;
            return atom;
        }

        private List<Atom> ProcessBody(EmailBody body)
        {
            if (!String.IsNullOrWhiteSpace(body.Text))
            {
                using (TextProcessor processor = new TextProcessor())
                {
                    return processor.Extract(Encoding.UTF8.GetBytes(body.Text)).ToList();
                }
            }

            if (!String.IsNullOrWhiteSpace(body.Html)) return HtmlContent.Extract(body.Html);

            if (body.Rtf != null && body.Rtf.Length > 0)
            {
                using (RtfProcessor processor = new RtfProcessor())
                {
                    return processor.Extract(body.Rtf).ToList();
                }
            }

            return new List<Atom>();
        }

        private List<Atom> ProcessAttachment(EmailAttachment attachment, Atom container, AttachmentBudget budget, int depth)
        {
            string? reason = null;

            if (!_Settings.IncludeAttachments) reason = "attachment processing is disabled";
            else if (depth > _Settings.MaxAttachmentDepth) reason = "the nesting depth limit of " + _Settings.MaxAttachmentDepth + " was reached";
            else if (budget.Count < 1) reason = "the attachment count limit of " + _Settings.MaxAttachmentCount + " was reached";

            if (reason == null)
            {
                budget.Count--;

                // A damaged or hostile attachment can fail in any way that its processor can, and must not affect the rest of the message
                try
                {
                    List<Atom> atoms = ExtractAttachment(attachment, budget, depth);
                    foreach (Atom atom in atoms) SetSource(atom, attachment.Name);
                    return atoms;
                }
                catch (NotSupportedException e)
                {
                    reason = e.Message;
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    reason = e.Message;
                    Log(SeverityEnum.Warn, Header + "unable to process attachment " + attachment.Name + ":" + Environment.NewLine + e.ToString());
                }
            }

            container.Subtitle = "Not processed: " + reason;
            return new List<Atom>();
        }

        private List<Atom> ExtractAttachment(EmailAttachment attachment, AttachmentBudget budget, int depth)
        {
            if (attachment.ReadMessage != null) return ProcessMessage(attachment.ReadMessage(), budget, depth);

            byte[] data = attachment.ReadData!();
            if (data.Length == 0) throw new NotSupportedException("the attachment is empty");
            if (data.Length > budget.Bytes) throw new NotSupportedException("the attachment size limit of " + _Settings.MaxAttachmentBytes + " bytes was reached");
            budget.Bytes -= data.Length;

            AttachmentProcessorFactory factory = new AttachmentProcessorFactory(_Settings, _ImageProcessorSettings);
            if (factory.IsMessage(attachment, data)) return ProcessMessage(Read(data), budget, depth);

            using (ProcessorBase processor = factory.Create(attachment, data, budget))
            {
                processor.Logger = Logger;
                return processor.Extract(data).ToList();
            }
        }

        private static void SetSource(Atom atom, string name)
        {
            atom.SourceName = atom.SourceName == null ? name : name + "/" + atom.SourceName;
            if (atom.Origin == null) atom.Origin = AtomOriginEnum.Attachment;
            if (atom.Quarks != null) foreach (Atom quark in atom.Quarks) SetSource(quark, name);
        }

        #endregion
    }
}
