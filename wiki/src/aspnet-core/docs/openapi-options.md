<!-- description: The VersionedOpenApiOptions settings that describe each generated OpenAPI document. -->

# OpenAPI Options

The OpenAPI options allows you to configure, customize, and extend the default behaviors when you add OpenAPI support.
The configuration options are specified by providing a callback to the appropriate extension method:

The `VersionedOpenApiOptions` has the following configuration settings:

- [Description](#description)
- [Document](#document)
- [DocumentDescription](#document-description)

## Description

The description provides the `ApiVersionDescription` for the current OpenAPI document being generated. This information
includes the API version, its group name, and whether it is deprecated.

## Document

This provides access to the current `OpenApiOptions`. These are the same options you would configure when you document
an unversioned API. Your configuration can be the same for all versions or vary version by version.

## Document Description

The document description provides the configuration settings for the current OpenAPI document being generated. The
`description` for an OpenAPI document is defined as text, but most user interfaces allow Markdown to be specified.
These additional settings control the text and format to be included in the `description` attribute.

The `OpenApiDocumentDescriptionOptions` provide the following configuration settings:

- [HidePolicyLinks](#hide-policy-links)
- [DeprecationNotice](#deprecation)
- [SunsetNotice](#sunset)

These settings also apply to each API in the document. An API is represented by a tag, which matches the API name by
default. If a policy applies to a specific API, by name or by name and version, then the same information is added to the
`description` of its tag. A policy that applies to an entire API version is only described by the document and is not
repeated for each tag. If a tag is applied to more than one API, then no policy is described for the tag. If an API is
implemented by a controller that has XML comments, they are added to the beginning of the tag `description`.

Minimal APIs do not have an equivalent way to describe a tag; `WithDescription` describes an operation. Use a document
transformer to provide a description instead. Register it with `ConfigureAll<OpenApiOptions>` so that it runs before any
policies are added to the description:

```csharp
builder.Services.ConfigureAll<OpenApiOptions>(
    options => options.AddDocumentTransformer(
        ( document, context, cancellationToken ) =>
        {
            if ( document.Tags?.FirstOrDefault( tag => tag.Name == "Orders" ) is { } orders )
            {
                orders.Description = "Place, update, and review orders.";
            }

            return Task.CompletedTask;
        } ) );
```

### Hide Policy Links

This setting controls whether deprecation or sunset policy links are displayed. The default value is `false`, which
means any defined policies links are displayed as bulleted list of hyperlinks. Policy links rendered for user interface
purposes must have the link type `text/html`.

Policies may define other types of links, but these are not shown in the user interface. These links are rendered in
OpenAPI documents in the `x-api-versioning` extension of the document or tag.

### Deprecation

If an API has an applicable deprecation policy, this setting defines the callback function used to generate the message
text based on the provided policy. The default setting returns a generic message in English indicating that the API is
deprecated if no date is specified or a date-specific message in English when the API became, or will become,
deprecated.

### Sunset

If an API has an applicable sunset policy, this setting defines the callback function used to generate the message text
based on the provided policy. If the policy does not have a date, then no message is generated; otherwise, a
date-specific message in English is generated indicating when the API became, or will become, sunset. A sunset policy is
for an API that is sunset and will no longer exist. The effective sunset policy date should always be in the future as
there should be no information about the API after it is sunset.

## XML Comments

XML comments are applied to the generated OpenAPI documents when `GenerateDocumentationFile` is `true` in a project. The
XML comments files in the output of the application are discovered automatically, which includes the application itself and
each project it references. The files for NuGet packages are not copied to the output by default. Set the
`CopyDocumentationFilesFromPackages` build property to `true` to include them.

XML comments apply to the entire application instead of a specific API version, so they are configured separately with
`XmlCommentsOptions`:

```csharp
builder.Services.Configure<XmlCommentsOptions>(
    options => options.Files.Add( Path.Combine( AppContext.BaseDirectory, "docs", "Models.xml" ) ) );
```

The `XmlCommentsOptions` provide the following configuration settings:

- `DiscoverFiles` indicates whether files are discovered. The default value is `true`. If the value is `false`, only the
  files that are explicitly added are used.
- `Files` contains the paths of additional files. These files have precedence over the files that are discovered.

If a member is documented by more than one file, the first file is used.

To change how XML comments are read, extend `XmlComments`. The source documents are available from its `Xml` property.
Register a transformer that uses it to replace the default one. The files are then specified by your implementation and
`XmlCommentsOptions` is not used:

```csharp
builder.Services.AddSingleton( new XmlCommentsTransformer( new MyXmlComments( path1, path2 ) ) );
```

To change how XML comments are applied, extend `XmlCommentsTransformer` and register it the same way.