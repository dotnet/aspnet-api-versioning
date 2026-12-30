// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi.Transformers;

using Asp.Versioning.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ApiExplorer;

/// <summary>
/// Represents the versioning policies to describe at some level of an OpenAPI document.
/// </summary>
internal readonly record struct ApiPolicies( bool IsDeprecated, DeprecationPolicy? Deprecation, SunsetPolicy? Sunset )
{
    public static ApiPolicies FromDocument( ApiVersionDescription api ) =>
        new( api.IsDeprecated, api.DeprecationPolicy, api.SunsetPolicy );

    public static ApiPolicies FromTag( ApiTag tag )
    {
        // the policies are resolved by api name and version, which are the same for every description
        var descriptions = tag.Descriptions;
        var first = descriptions[0];

        return new( descriptions.All( description => description.IsDeprecated ), first.DeprecationPolicy, first.SunsetPolicy );
    }

    // a policy that applies to an entire api version is the same instance everywhere. policies that are different
    // instances, but have the same content are a user choice
    public ApiPolicies Except( ApiPolicies other ) =>
        new(
            IsDeprecated && !other.IsDeprecated && other.Deprecation is null,
            ReferenceEquals( Deprecation, other.Deprecation ) ? default : Deprecation,
            ReferenceEquals( Sunset, other.Sunset ) ? default : Sunset );
}