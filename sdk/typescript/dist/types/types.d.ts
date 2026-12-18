export interface TypeDetectionResponse {
    MimeType: string;
    Extension: string;
    Type: string;
}
export type ExtractAtomResponse = Atom[];
export type ChunkStrategyEnum = 'FixedTokenCount' | 'SentenceBased' | 'ParagraphBased' | 'RegexBased' | 'WholeList' | 'ListEntry' | 'Row' | 'RowWithHeaders' | 'RowGroupWithHeaders' | 'KeyValuePairs' | 'WholeTable';
export type OverlapStrategyEnum = 'SlidingWindow' | 'SentenceBoundaryAware' | 'SemanticBoundaryAware';
export interface ChunkingConfiguration {
    Enable?: boolean;
    Strategy?: ChunkStrategyEnum;
    FixedTokenCount?: number;
    OverlapCount?: number;
    OverlapPercentage?: number;
    OverlapStrategy?: OverlapStrategyEnum;
    RowGroupSize?: number;
    ContextPrefix?: string;
    RegexPattern?: string;
}
export interface ApiProcessorSettings {
    TrimText?: boolean;
    RemoveBinaryFromText?: boolean;
    ExtractAtomsFromImages?: boolean;
    Chunking?: ChunkingConfiguration;
    ColumnDelimiter?: string;
    HasHeaderRow?: boolean;
    RowsPerAtom?: number;
    BuildHierarchy?: boolean;
    ExtractMetadata?: boolean;
    MaxDepth?: number;
    PropertyHandling?: string;
    PreserveOriginalStructure?: boolean;
    RootElementName?: string;
    IncludeAttributes?: boolean;
    IncludeComments?: boolean;
    IncludeFootnotes?: boolean;
    IncludeEndnotes?: boolean;
    IncludeSpeakerNotes?: boolean;
    IncludeAttachments?: boolean;
    MaxAttachmentDepth?: number;
    MaxAttachmentCount?: number;
    MaxAttachmentBytes?: number;
    TesseractLanguage?: string;
    SheetNames?: string[];
    IncludeFormulas?: boolean;
    IncludeHiddenSheets?: boolean;
}
export type AtomOriginEnum = 'Body' | 'Notes' | 'Comment' | 'Footnote' | 'Endnote' | 'MessageHeader' | 'Attachment';
export interface DocumentMetadata {
    Type: TypeDetectionResponse;
    Title?: string | null;
    Author?: string | null;
    LastModifiedBy?: string | null;
    Subject?: string | null;
    Description?: string | null;
    Keywords?: string | null;
    Language?: string | null;
    Application?: string | null;
    Created?: string | null;
    Modified?: string | null;
    Properties: Record<string, string>;
}
export interface AtomRequest {
    Settings?: ApiProcessorSettings;
    Data: string;
}
export interface Chunk {
    Position: number;
    Length: number;
    Text: string;
    MD5Hash: string;
    SHA1Hash: string;
    SHA256Hash: string;
}
export interface Atom {
    GUID: string;
    Type: string;
    Position: number;
    Length: number;
    MD5Hash: string;
    SHA1Hash: string;
    SHA256Hash: string;
    Formatting: string;
    Text: string;
    Title?: string;
    Subtitle?: string;
    SheetName?: string;
    CellIdentifier?: string;
    PageNumber?: number;
    Origin?: AtomOriginEnum;
    Author?: string;
    Created?: string;
    ReferenceGUID?: string;
    ReferenceText?: string;
    SourceName?: string;
    HeaderLevel?: number;
    Quarks?: Quark[];
    Chunks?: Chunk[];
}
export interface Quark {
    ParentGUID: string;
    GUID: string;
    Type: string;
    Position: number;
    Length: number;
    MD5Hash: string;
    SHA1Hash: string;
    SHA256Hash: string;
    Formatting: string;
    Text: string;
    Table?: any;
    Origin?: AtomOriginEnum;
    Author?: string;
    Created?: string;
    ReferenceGUID?: string;
    ReferenceText?: string;
    SourceName?: string;
    HeaderLevel?: number;
    Quarks?: any[];
}
