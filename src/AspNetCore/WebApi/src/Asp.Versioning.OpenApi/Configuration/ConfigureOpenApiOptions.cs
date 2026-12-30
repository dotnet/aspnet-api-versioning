// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable CA1812

namespace Asp.Versioning.OpenApi.Configuration;

using Asp.Versioning.ApiExplorer;
using Asp.Versioning.OpenApi.Reflection;
using Asp.Versioning.OpenApi.Transformers;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;

internal sealed class ConfigureOpenApiOptions(
    XmlCommentsTransformer xmlComments,
    GrpcWellKnownTypeSchemaTransformer grpcWellKnownTypes,
    IApiVersionDescriptionProvider provider,
    IApiDescriptionGroupCollectionProvider apiDescriptionProvider,
    VersionedOpenApiOptionsFactory factory )
    : IPostConfigureOptions<OpenApiOptions>
{
    public void PostConfigure( string? name, OpenApiOptions options )
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var descriptions = provider.ApiVersionDescriptions;

        for ( var i = 0; i < descriptions.Count; i++ )
        {
            var description = descriptions[i];

            if ( !comparer.Equals( name, description.GroupName ) )
            {
                continue;
            }

            var context = new VersionedOpenApiOptionsFactory.Context()
            {
                Name = name,
                Description = description,
                Options = options,
                OnCreated = versionedOptions =>
                    Configure( versionedOptions, xmlComments, grpcWellKnownTypes, apiDescriptionProvider ),
            };

            factory.CreateAndConfigure( context );
            break;
        }
    }

    private static void Configure(
        VersionedOpenApiOptions versionedOptions,
        XmlCommentsTransformer xmlComments,
        GrpcWellKnownTypeSchemaTransformer grpcWellKnownTypes,
        IApiDescriptionGroupCollectionProvider apiDescriptionProvider )
    {
        var options = versionedOptions.Document;
        var apiExplorer = new ApiExplorerTransformer( versionedOptions );
        var modelMetadata = new ModelMetadataSchemaTransformer( apiDescriptionProvider, versionedOptions );

        options.SetDocumentName( versionedOptions.Description.GroupName );
        options.AddSchemaTransformer( apiExplorer );
        options.AddSchemaTransformer( grpcWellKnownTypes );
        options.AddSchemaTransformer( modelMetadata );
        options.AddOperationTransformer( apiExplorer );

        if ( !xmlComments.IsEmpty )
        {
            options.AddSchemaTransformer( xmlComments );
            options.AddOperationTransformer( xmlComments );

            // policies are appended to the comments, so the comments must come first
            options.AddDocumentTransformer( xmlComments );
        }

        options.AddDocumentTransformer( apiExplorer );
    }
}