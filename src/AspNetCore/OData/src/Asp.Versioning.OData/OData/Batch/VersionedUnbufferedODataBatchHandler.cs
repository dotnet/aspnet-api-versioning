// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OData.Batch;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OData.Batch;
using Microsoft.AspNetCore.OData.Extensions;

/// <summary>
/// Represents a versioned, unbuffered OData batch handler.
/// </summary>
[CLSCompliant( false )]
public class VersionedUnbufferedODataBatchHandler : UnbufferedODataBatchHandler
{
    /// <inheritdoc />
    public override Uri GetBaseUri( HttpRequest request )
    {
        ArgumentNullException.ThrowIfNull( request );

        // the base implementation replaces the service root with the route template (e.g. v{version:apiVersion}),
        // which then fails sub-request validation. restore the root resolved by the batch path mapping.
        var feature = request.ODataFeature();
        var root = feature.RoutePrefix;
        var baseUri = base.GetBaseUri( request );

        feature.RoutePrefix = root;
        return baseUri;
    }

    /// <inheritdoc />
    public override async Task ProcessBatchAsync( HttpContext context, RequestDelegate nextHandler )
    {
        using var scope = new ODataBatchRequestServicesScope( context );
        await base.ProcessBatchAsync( context, nextHandler ).ConfigureAwait( true );
    }
}