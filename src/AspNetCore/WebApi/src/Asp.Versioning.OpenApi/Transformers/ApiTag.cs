// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi.Transformers;

using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi;

/// <summary>
/// Represents an OpenAPI tag and the descriptions of the API that it represents.
/// </summary>
internal sealed class ApiTag
{
    private readonly List<ApiDescription> descriptions = [];

    private ApiTag( OpenApiTag tag ) => Tag = tag;

    public OpenApiTag Tag { get; }

    public IReadOnlyList<ApiDescription> Descriptions => descriptions;

    // a tag usually represents a single api, but a user-defined tag can be applied to any number of them. there isn't
    // any one api that can describe such a tag so it is not included
    public static IEnumerable<ApiTag> FromDocument(
        OpenApiDocument document,
        IReadOnlyList<ApiDescriptionGroup> groups,
        Func<ApiDescription, bool> shouldInclude )
    {
        if ( document.Tags is not { Count: > 0 } tags )
        {
            return [];
        }

        var mapping = new Dictionary<string, ApiTag>( tags.Count, StringComparer.Ordinal );

        foreach ( var tag in tags )
        {
            if ( !string.IsNullOrEmpty( tag.Name ) )
            {
                mapping.TryAdd( tag.Name, new( tag ) );
            }
        }

        foreach ( var description in groups.SelectMany( group => group.Items ).Where( shouldInclude ) )
        {
            foreach ( var name in GetTagNames( description ) )
            {
                if ( mapping.TryGetValue( name, out var tag ) )
                {
                    tag.descriptions.Add( description );
                }
            }
        }

        return mapping.Values.Where( tag => tag.IsSingleApi() );
    }

    // REF: https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/OpenApi/src/Services/OpenApiDocumentService.cs#L347
    private static IEnumerable<string> GetTagNames( ApiDescription description )
    {
        var action = description.ActionDescriptor;

        if ( action.EndpointMetadata?.OfType<ITagsMetadata>().LastOrDefault() is { } metadata )
        {
            return metadata.Tags.Distinct( StringComparer.Ordinal );
        }

        return action.RouteValues.TryGetValue( "controller", out var name ) && name is not null ? [name] : [];
    }

    private bool IsSingleApi()
    {
        if ( descriptions.Count == 0 )
        {
            return false;
        }

        var first = descriptions[0];
        var name = first.ActionDescriptor.ApiVersionMetadata.Name;

        for ( var i = 1; i < descriptions.Count; i++ )
        {
            var other = descriptions[i];

            if ( other.ApiVersion != first.ApiVersion
                 || !StringComparer.OrdinalIgnoreCase.Equals( other.ActionDescriptor.ApiVersionMetadata.Name, name ) )
            {
                return false;
            }
        }

        return true;
    }
}