namespace DocumentAtom.Testing.Shared.Suites
{
    using System;
    using System.IO;
    using DocumentAtom.Core.Api;
    using DocumentAtom.Documents.Email;
    using DocumentAtom.Documents.PowerPoint;
    using DocumentAtom.Documents.Word;
    using DocumentAtom.Server;
    using SerializationHelper;
    using Touchstone.Core;

    /// <summary>
    /// Suite covering the way the server applies the settings supplied with a request.
    /// </summary>
    internal static class ServerSuites
    {
        internal static TestSuiteDescriptor Settings()
        {
            return new SuiteBuilder("Server.Settings")
                .Case("AttachmentLimits", "Requests can lower the attachment limits but not raise them", () =>
                {
                    EmailProcessorSettings raised = Processor().ApplyApiSettings(new EmailProcessorSettings(), new ApiProcessorSettings { MaxAttachmentDepth = 10, MaxAttachmentCount = 1000000, MaxAttachmentBytes = Int64.MaxValue });
                    EmailProcessorSettings defaults = new EmailProcessorSettings();
                    Check.Equal(defaults.MaxAttachmentDepth, raised.MaxAttachmentDepth);
                    Check.Equal(defaults.MaxAttachmentCount, raised.MaxAttachmentCount);
                    Check.Equal(defaults.MaxAttachmentBytes, raised.MaxAttachmentBytes);

                    EmailProcessorSettings lowered = Processor().ApplyApiSettings(new EmailProcessorSettings(), new ApiProcessorSettings { MaxAttachmentDepth = 0, MaxAttachmentCount = 1, MaxAttachmentBytes = 2, IncludeAttachments = false });
                    Check.Equal(0, lowered.MaxAttachmentDepth);
                    Check.Equal(1, lowered.MaxAttachmentCount);
                    Check.Equal(2L, lowered.MaxAttachmentBytes);
                    Check.False(lowered.IncludeAttachments);
                    Check.Throws<InvalidSettingException>(() => Processor().ApplyApiSettings(new EmailProcessorSettings(), new ApiProcessorSettings { MaxAttachmentCount = -1 }));
                })
                .Case("Content", "Requests can exclude notes and annotations", () =>
                {
                    ApiProcessorSettings api = new ApiProcessorSettings { IncludeSpeakerNotes = false, IncludeComments = false, IncludeFootnotes = false, IncludeEndnotes = false };
                    Check.False(Processor().ApplyApiSettings(new PptxProcessorSettings(), api).IncludeSpeakerNotes);
                    DocxProcessorSettings docx = Processor().ApplyApiSettings(new DocxProcessorSettings(), api);
                    Check.False(docx.IncludeComments || docx.IncludeFootnotes || docx.IncludeEndnotes);
                    Check.True(Processor().ApplyApiSettings(new DocxProcessorSettings(), new ApiProcessorSettings()).IncludeComments);
                })
                .Case("Language", "Requests can select installed OCR languages, and others are reported as invalid", () =>
                {
                    AtomRequestProcessor processor = Processor();
                    Check.Equal("eng", processor.GetLanguage(null));
                    Check.Equal("eng+deu", processor.BuildImageSettings(new ApiProcessorSettings { TesseractLanguage = "eng+deu" }).TesseractLanguage);
                    InvalidSettingException e = Check.Throws<InvalidSettingException>(() => processor.GetLanguage(new ApiProcessorSettings { TesseractLanguage = "fra" }));
                    Check.Contains("fra.traineddata", e.Message);
                    Check.Throws<InvalidSettingException>(() => processor.GetLanguage(new ApiProcessorSettings { TesseractLanguage = "../eng" }));
                })
                .Build("Server request settings");
        }

        private static AtomRequestProcessor Processor()
        {
            string directory = Path.Combine(Workspace.Root, "server-tessdata");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "eng.traineddata"), String.Empty);
            File.WriteAllText(Path.Combine(directory, "deu.traineddata"), String.Empty);

            ServerSettings settings = new ServerSettings();
            settings.Tesseract.DataDirectory = directory;
            settings.Tesseract.Language = "eng";
            return new AtomRequestProcessor(new ServerRuntimeContext(String.Empty, new Serializer(), settings, null!, null!));
        }
    }
}
