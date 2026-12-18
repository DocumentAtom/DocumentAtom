namespace DocumentAtom.McpServer.Registrations
{
    using System;
    using System.Text.Json;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.McpServer.Classes;
    using DocumentAtom.Sdk;
    using SerializationHelper;
    using Voltaic;

    /// <summary>
    /// Registration methods for email operations.
    /// </summary>
    public static class EmailRegistrations
    {
        #region HTTP-Tools

        /// <summary>
        /// Registers email tools on HTTP server.
        /// </summary>
        /// <param name="server">HTTP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterHttpTools(McpHttpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterTool(
                "email_process",
                "Process an email message (EML or MSG), including its attachments, and extract atoms",
                new
                {
                    type = "object",
                    properties = new
                    {
                        data = new { type = "string", description = "Base64-encoded email message data" },
                        extractOcr = new { type = "boolean", description = "Whether to extract text from images using OCR (default: false)" },
                        tesseractLanguage = new { type = "string", description = "Tesseract languages for OCR, for example eng or eng+deu (default: the language configured on the DocumentAtom server)" }
                    },
                    required = new[] { "data" }
                },
                (args) => ProcessEmail(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region TCP-Methods

        /// <summary>
        /// Registers email methods on TCP server.
        /// </summary>
        /// <param name="server">TCP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterTcpMethods(McpTcpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("email_process", (args) => ProcessEmail(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region WebSocket-Methods

        /// <summary>
        /// Registers email methods on WebSocket server.
        /// </summary>
        /// <param name="server">WebSocket server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterWebSocketMethods(McpWebsocketsServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("email_process", (args) => ProcessEmail(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region Private-Methods

        private static string ProcessEmail(JsonElement args, DocumentAtomSdk sdk, Serializer serializer)
        {
            byte[] data = DocumentAtomMcpServerHelpers.GetDataRequired(args, "Email message");
            List<Atom>? atoms = sdk.Atom.ProcessEmail(data, DocumentAtomMcpServerHelpers.GetOcrSettings(args)).GetAwaiter().GetResult();
            return serializer.SerializeJson(atoms, true);
        }

        #endregion
    }
}
