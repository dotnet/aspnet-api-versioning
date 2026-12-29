// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.Routing;

using Microsoft.AspNetCore.Routing.Matching;
using Microsoft.Extensions.Logging;

/// <summary>
/// Represents the edges to the client error endpoints, which are the same for every node in the route table.
/// </summary>
/// <remarks>
/// A large application can have tens of thousands of nodes. The edges are immutable so that they can be shared by all of
/// them, including when more than one route table is built at the same time.
/// </remarks>
internal sealed class RejectionEdges
{
    internal const int Count = 6;
    private readonly ApiVersioningOptions options;
    private readonly PolicyNodeEdge[] edges;

    internal RejectionEdges( ApiVersioningOptions options, ILogger logger )
    {
        this.options = options;
        edges =
        [
            new( EdgeKey.Malformed, [MalformedApiVersionEndpoint.New( logger, options )] ),
            new( EdgeKey.Ambiguous, [AmbiguousApiVersionEndpoint.New( logger )] ),
            new( EdgeKey.Unspecified, [UnspecifiedApiVersionEndpoint.New( logger, options )] ),
            new( EdgeKey.Unsupported, [UnsupportedApiVersionEndpoint.New( options )] ),
            new( EdgeKey.UnsupportedMediaType, [UnsupportedMediaTypeEndpoint.New( options )] ),
            new( EdgeKey.NotAcceptable, [NotAcceptableEndpoint.New( options )] ),
        ];
    }

    internal ReadOnlySpan<PolicyNodeEdge> Items => edges;

    internal bool IsFor( ApiVersioningOptions otherOptions ) => ReferenceEquals( options, otherOptions );
}