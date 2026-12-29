// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;
using Microsoft.AspNetCore.Routing.Patterns;

internal sealed class EdgeBuilder
{
    private readonly bool versionsByUrl;
    private readonly bool unspecifiedAllowed;
    private readonly string constraintName;
    private readonly RejectionEdges rejections;
    private readonly HashSet<EdgeKey> keys;
    private readonly Dictionary<EdgeKey, List<Endpoint>> edges;
    private readonly HashSet<RoutePattern> routePatterns = new( new RoutePatternComparer() );
    private EdgeKey assumeDefault = EdgeKey.AssumeDefault;
    private List<Endpoint>? unversioned;

    public EdgeBuilder(
        int capacity,
        IApiVersionParameterSource source,
        ApiVersioningOptions options,
        RejectionEdges rejections )
    {
        this.rejections = rejections;
        versionsByUrl = source.VersionsByUrl();
        unspecifiedAllowed = options.AssumeDefaultVersionWhenUnspecified;
        constraintName = options.RouteConstraintName;
        keys = new( capacity + 1 );
        edges = new( capacity + 1 );
    }

    public IReadOnlyList<PolicyNodeEdge> Build()
    {
        routePatterns.TrimExcess();

        var results = new List<PolicyNodeEdge>( RejectionEdges.Count + edges.Count + 1 );

        if ( unversioned is null )
        {
            results.AddRange( rejections.Items );
        }
        else
        {
            // an endpoint without ApiVersionMetadata is not versioned and must never have an API versioning policy
            // enforced against it. the endpoints of an edge become the candidates of the destination it jumps to,
            // which means an endpoint that is omitted from an edge is unreachable. carry the unversioned endpoints
            // into every edge so they remain a candidate for any destination the jump table can select. a client error
            // endpoint always sorts last, so an unversioned endpoint that matches will be selected ahead of it
            foreach ( var edge in rejections.Items )
            {
                // the rejection edges are shared and must not be changed
                results.Add( new( edge.State, [.. edge.Endpoints, .. unversioned] ) );
            }

            foreach ( var endpoints in edges.Values )
            {
                endpoints.AddRange( unversioned );
            }

            // the jump table can also exit to the destination of the enclosing node; for example, a 404 when versioning
            // by url segment only. that destination has no edge, so provide one that the policy can redirect the exit to
            edges.Add( EdgeKey.Unversioned, [.. unversioned] );
        }

        // every edge becomes a separate branch of the route table. api versions that lead to the same endpoints
        // share a single edge so that an identical branch is not repeated for each version
        var distinct = new Dictionary<List<Endpoint>, (EdgeKey Key, List<ApiVersion> Others)>( EndpointListComparer.Instance );

        foreach ( var (key, endpoints) in edges )
        {
            if ( key.EndpointType != EndpointType.UserDefined )
            {
                results.Add( new( key, endpoints ) );
            }
            else if ( distinct.TryGetValue( endpoints, out var existing ) )
            {
                existing.Others.Add( key.ApiVersion );
            }
            else
            {
                distinct.Add( endpoints, (key, []) );
            }
        }

        foreach ( var (endpoints, (key, others)) in distinct )
        {
            results.Add( new( others.Count == 0 ? key : key.With( others ), endpoints ) );
        }

        return results;
    }

    public void AddUnversioned( Endpoint endpoint ) => ( unversioned ??= [] ).Add( endpoint );

    public void Add( RouteEndpoint endpoint )
    {
        if ( unspecifiedAllowed )
        {
            Add( ref assumeDefault, endpoint );
        }
    }

    public void Add( RouteEndpoint endpoint, ApiVersion apiVersion, ApiVersionMetadata metadata )
    {
        // use a singleton of all route patterns that version by url segment. this is needed to extract the value for
        // selecting a destination in the jump table. any matching template will do and every edge should have the same
        // list known through the application, which may be zero
        var key = new EdgeKey( apiVersion, metadata, routePatterns );

        Add( ref key, endpoint );

        // include version-neutral endpoints when assuming the default so they are also considered when unspecified
        if ( unspecifiedAllowed && metadata.IsApiVersionNeutral && apiVersion == ApiVersion.Neutral )
        {
            Add( ref assumeDefault, endpoint );
        }
    }

    private void Add( ref EdgeKey key, RouteEndpoint endpoint )
    {
        if ( keys.TryGetValue( key, out var existing ) )
        {
            key = existing;
        }
        else
        {
            keys.Add( key );
        }

        var routePattern = endpoint.RoutePattern;
        var needsRoutePattern = versionsByUrl && routePattern.HasVersionConstraint( constraintName );

        if ( needsRoutePattern )
        {
            routePatterns.Add( routePattern );
        }

        if ( !edges.TryGetValue( key, out var endpoints ) )
        {
            edges.Add( key, endpoints = [] );
        }

        endpoints.Add( endpoint );
    }

    private sealed class EndpointListComparer : IEqualityComparer<List<Endpoint>>
    {
        internal static readonly EndpointListComparer Instance = new();

        public bool Equals( List<Endpoint>? x, List<Endpoint>? y ) =>
            ReferenceEquals( x, y ) || ( x is not null && y is not null && x.SequenceEqual( y ) );

        public int GetHashCode( List<Endpoint> obj )
        {
            var hash = default( HashCode );

            for ( var i = 0; i < obj.Count; i++ )
            {
                hash.Add( obj[i] );
            }

            return hash.ToHashCode();
        }
    }
}