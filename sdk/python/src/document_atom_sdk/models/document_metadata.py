from datetime import datetime
from typing import Dict, Optional

from pydantic import BaseModel, ConfigDict, Field

from .type_detection_result import TypeDetectionResultModel


class DocumentMetadataModel(BaseModel):
    """
    Document-level metadata. Values that the document does not state are None.
    """

    type: Optional[TypeDetectionResultModel] = Field(default=None, alias="Type")
    title: Optional[str] = Field(default=None, alias="Title")
    author: Optional[str] = Field(default=None, alias="Author")
    last_modified_by: Optional[str] = Field(default=None, alias="LastModifiedBy")
    subject: Optional[str] = Field(default=None, alias="Subject")
    description: Optional[str] = Field(default=None, alias="Description")
    keywords: Optional[str] = Field(default=None, alias="Keywords")
    language: Optional[str] = Field(default=None, alias="Language")
    application: Optional[str] = Field(default=None, alias="Application")
    created: Optional[datetime] = Field(default=None, alias="Created")
    modified: Optional[datetime] = Field(default=None, alias="Modified")
    properties: Dict[str, str] = Field(default_factory=dict, alias="Properties")
    model_config = ConfigDict(populate_by_name=True)
