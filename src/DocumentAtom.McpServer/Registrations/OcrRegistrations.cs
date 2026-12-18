namespace DocumentAtom.McpServer.Registrations
{
    using System;
    using System.Text.Json;
    using DocumentAtom.McpServer.Classes;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Sdk;
    using SerializationHelper;
    using Voltaic;

    /// <summary>
    /// Registration methods for OCR operations.
    /// </summary>
    public static class OcrRegistrations
    {
        #region HTTP-Tools

        /// <summary>
        /// Registers OCR tools on HTTP server.
        /// </summary>
        /// <param name="server">HTTP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterHttpTools(McpHttpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterTool(
                "ocr_process",
                "Process an image and extract text using OCR",
                new
                {
                    type = "object",
                    properties = new
                    {
                        data = new { type = "string", description = "Base64-encoded image data (PNG format)" },
                        tesseractLanguage = new { type = "string", description = "Tesseract languages for OCR, for example eng or eng+deu (default: the language configured on the DocumentAtom server)" }
                    },
                    required = new[] { "data" }
                },
                (args) =>
                {
                    if (!args.HasValue) throw new ArgumentException("Parameters required");
                    if (!args.ToJsonElement().TryGetProperty("data", out JsonElement dataProp))
                        throw new ArgumentException("Image data is required");

                    string base64Data = dataProp.GetString() ?? throw new ArgumentException("Image data cannot be null");
                    byte[] imageData = Convert.FromBase64String(base64Data);

                    List<Atom> atoms = sdk.Atom.ProcessOcr(imageData, DocumentAtomMcpServerHelpers.GetLanguageSettings(args.ToJsonElement())).GetAwaiter().GetResult();
                    return serializer.SerializeJson(atoms, true);
                });
        }

        #endregion

        #region TCP-Methods

        /// <summary>
        /// Registers OCR methods on TCP server.
        /// </summary>
        /// <param name="server">TCP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterTcpMethods(McpTcpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("ocr_process", (args) =>
            {
                if (!args.HasValue) throw new ArgumentException("Parameters required");
                if (!args.ToJsonElement().TryGetProperty("data", out JsonElement dataProp))
                    throw new ArgumentException("Image data is required");

                string base64Data = dataProp.GetString() ?? throw new ArgumentException("Image data cannot be null");
                byte[] imageData = Convert.FromBase64String(base64Data);

                List<Atom> atoms =sdk.Atom.ProcessOcr(imageData, DocumentAtomMcpServerHelpers.GetLanguageSettings(args.ToJsonElement())).GetAwaiter().GetResult();
                return serializer.SerializeJson(atoms, true);
            });
        }

        #endregion

        #region WebSocket-Methods

        /// <summary>
        /// Registers OCR methods on WebSocket server.
        /// </summary>
        /// <param name="server">WebSocket server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterWebSocketMethods(McpWebsocketsServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("ocr_process", (args) =>
            {
                if (!args.HasValue) throw new ArgumentException("Parameters required");
                if (!args.ToJsonElement().TryGetProperty("data", out JsonElement dataProp))
                    throw new ArgumentException("Image data is required");

                string base64Data = dataProp.GetString() ?? throw new ArgumentException("Image data cannot be null");
                byte[] imageData = Convert.FromBase64String(base64Data);

                List<Atom> atoms =sdk.Atom.ProcessOcr(imageData, DocumentAtomMcpServerHelpers.GetLanguageSettings(args.ToJsonElement())).GetAwaiter().GetResult();
                return serializer.SerializeJson(atoms, true);
            });
        }

        #endregion
    }
}
