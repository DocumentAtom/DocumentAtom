import io
from typing import BinaryIO, Union

from ..mixins import MetadataReadableAPIResource
from ..models.document_metadata import DocumentMetadataModel


class Metadata(MetadataReadableAPIResource):
    """
    Document metadata resource class.
    """

    RESOURCE_NAME: str = "metadata"

    @classmethod
    def read(
        cls, file_input: Union[str, bytes, BinaryIO, io.BytesIO]
    ) -> DocumentMetadataModel:
        """
        Detect the type of a document and read its metadata.

        Args:
            file_input: File path (str), bytes, or file-like object

        Returns:
            DocumentMetadataModel containing the type, title, author, dates, and other metadata
        """
        return DocumentMetadataModel.model_validate(super().read(file_input))
