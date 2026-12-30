// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi;

/// <summary>
/// Represents the configuration options for the XML comments applied to OpenAPI documents.
/// </summary>
/// <remarks>These options apply to the application as a whole and are shared by the OpenAPI document of every API
/// version.</remarks>
public class XmlCommentsOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether XML comments files are discovered.
    /// </summary>
    /// <value>True if the XML comments files in the application output are discovered; otherwise, false. The default
    /// value is <c>true</c>.</value>
    /// <remarks>The output of an application contains the XML comments file of the application and each project it
    /// references that generates one. The XML comments file of a referenced package is only included when the
    /// <c>CopyDocumentationFilesFromPackages</c> build property is <c>true</c>.</remarks>
    public bool DiscoverFiles { get; set; } = true;

    /// <summary>
    /// Gets the paths of additional XML comments files.
    /// </summary>
    /// <value>A list of XML comments file paths.</value>
    /// <remarks>These files have precedence over the files that are discovered. If a member is documented by more than
    /// one file, the first file is used. A discovered file with the same name as a file in the list is ignored. A file
    /// that does not exist is also ignored.</remarks>
    public IList<string> Files { get; } = [];
}