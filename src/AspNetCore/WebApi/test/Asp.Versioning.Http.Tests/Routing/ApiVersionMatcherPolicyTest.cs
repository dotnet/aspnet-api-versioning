// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.Routing;

using Asp.Versioning.ApiExplorer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using System.Net;

public class ApiVersionMatcherPolicyTest
{
    [Fact]
    public void applies_to_endpoints_should_return_true_for_api_versioned_endpoints()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy();
        var items = new object[]
        {
            new ApiVersionMetadata( ApiVersionModel.Default, ApiVersionModel.Default ),
        };
        var endpoints = new Endpoint[] { new( Limbo, new( items ), default ) };

        // act
        var result = policy.AppliesToEndpoints( endpoints );

        // assert
        result.Should().BeTrue();
    }

    [Fact]
    public void applies_to_endpoints_should_return_false_for_normal_endpoints()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy();
        var endpoints = new Endpoint[] { new( Limbo, new(), default ) };

        // act
        var result = policy.AppliesToEndpoints( endpoints );

        // assert
        result.Should().BeFalse();
    }

    [Fact]
    public void apply_should_use_400_endpoint_for_ambiguous_api_version()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();

        feature.SetupProperty( f => f.RawRequestedApiVersions, ["1.0", "2.0"] );

        var options = new ApiVersioningOptions()
        {
            ApiVersionReader = new QueryStringApiVersionReader(),
        };
        var policy = NewApiVersionMatcherPolicy( options );
        var httpContext = NewHttpContext( feature, queryParameters: new() { ["api-version"] = new( ["1.0", "2.0"] ) } );
        var model = new ApiVersionModel(
            declaredVersions: [new( 1, 0 ), new( 2, 0 )],
            supportedVersions: [new( 1, 0 ), new( 2, 0 )],
            deprecatedVersions: [],
            advertisedVersions: [],
            deprecatedAdvertisedVersions: [] );
        var routePattern = RoutePatternFactory.Parse( "api/values" );
        var builder = new RouteEndpointBuilder( Limbo, routePattern, 0 )
        {
            Metadata = { new ApiVersionMetadata( model, model ) },
        };
        var endpoints = new[] { builder.Build() };
        var edges = policy.GetEdges( endpoints );
        var tableEdges = new List<PolicyJumpTableEdge>();

        for ( var i = 0; i < edges.Count; i++ )
        {
            tableEdges.Add( new( edges[i].State, i ) );
        }

        var jumpTable = policy.BuildJumpTable( 42, tableEdges );

        // act
        var endpoint = edges[jumpTable.GetDestination( httpContext )].Endpoints[0];

        // assert
        endpoint.DisplayName.Should().Be( "400 Ambiguous API Version" );
    }

    [Fact]
    public async Task apply_should_have_candidate_for_matched_api_version()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var items = new object[] { new ApiVersionMetadata( model, model ) };
        var endpoint = new Endpoint( Limbo, new( items ), default );
        var candidates = new CandidateSet( [endpoint], [[]], [0] );
        var policy = NewApiVersionMatcherPolicy();

        feature.SetupProperty( f => f.RequestedApiVersion, new ApiVersion( 1, 0 ) );

        var httpContext = NewHttpContext( feature );

        // act
        await policy.ApplyAsync( httpContext, candidates );

        // assert
        candidates.IsValidCandidate( 0 ).Should().BeTrue();
    }

    [Fact]
    public async Task apply_should_use_400_endpoint_for_unmatched_api_version()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();

        feature.SetupProperty( f => f.RawRequestedApiVersion, "2.0" );
        feature.SetupProperty( f => f.RawRequestedApiVersions, ["2.0"] );
        feature.SetupProperty( f => f.RequestedApiVersion, new ApiVersion( 2, 0 ) );

        var policy = NewApiVersionMatcherPolicy();
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var items = new object[] { new ApiVersionMetadata( model, model ) };
        var endpoint = new Endpoint( Limbo, new( items ), default );
        var candidates = new CandidateSet( [endpoint], [[]], [0] );
        var httpContext = NewHttpContext( feature );

        // act
        await policy.ApplyAsync( httpContext, candidates );

        // assert
        httpContext.GetEndpoint().DisplayName.Should().Be( "400 Unsupported API Version" );
    }

    [Fact]
    public void apply_should_use_400_endpoint_for_invalid_api_version()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();

        feature.SetupProperty( f => f.RawRequestedApiVersions, ["blah"] );

        var options = new ApiVersioningOptions()
        {
            ApiVersionReader = new QueryStringApiVersionReader(),
        };
        var policy = NewApiVersionMatcherPolicy( options );
        var httpContext = NewHttpContext( feature, queryParameters: new() { ["api-version"] = new( ["blah"] ) } );
        var model = new ApiVersionModel(
            declaredVersions: [new( 1, 0 )],
            supportedVersions: [new( 1, 0 )],
            deprecatedVersions: [],
            advertisedVersions: [],
            deprecatedAdvertisedVersions: [] );
        var routePattern = RoutePatternFactory.Parse( "api/values" );
        var builder = new RouteEndpointBuilder( Limbo, routePattern, 0 )
        {
            Metadata = { new ApiVersionMetadata( model, model ) },
        };
        var endpoints = new[] { builder.Build() };
        var edges = policy.GetEdges( endpoints );
        var tableEdges = new List<PolicyJumpTableEdge>();

        for ( var i = 0; i < edges.Count; i++ )
        {
            tableEdges.Add( new( edges[i].State, i ) );
        }

        var jumpTable = policy.BuildJumpTable( 42, tableEdges );

        // act
        var endpoint = edges[jumpTable.GetDestination( httpContext )].Endpoints[0];

        // assert
        endpoint.DisplayName.Should().Be( "400 Invalid API Version" );
    }

    [Fact]
    public async Task apply_should_use_400_endpoint_for_unspecified_api_version()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();

        feature.SetupProperty( f => f.RawRequestedApiVersion, default );
        feature.SetupProperty( f => f.RawRequestedApiVersions, [] );
        feature.SetupProperty( f => f.RequestedApiVersion, default );

        var policy = NewApiVersionMatcherPolicy();
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var items = new object[] { new ApiVersionMetadata( model, model ) };
        var endpoint = new Endpoint( Limbo, new( items ), "Test" );
        var candidates = new CandidateSet( [endpoint], [[]], [0] );
        var httpContext = NewHttpContext( feature );

        // act
        await policy.ApplyAsync( httpContext, candidates );

        // assert
        httpContext.GetEndpoint().DisplayName.Should().Be( "400 Unspecified API Version" );
    }

    [Fact]
    public async Task apply_should_have_candidate_for_unspecified_api_version()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var items = new object[] { new ApiVersionMetadata( model, model ) };
        var endpoint = new Endpoint( Limbo, new( items ), default );
        var candidates = new CandidateSet( [endpoint], [[]], [0] );
        var options = new ApiVersioningOptions() { AssumeDefaultVersionWhenUnspecified = true };
        var policy = NewApiVersionMatcherPolicy( options );

        feature.SetupProperty( f => f.RawRequestedApiVersion, default );
        feature.SetupProperty( f => f.RequestedApiVersion, default );

        var httpContext = NewHttpContext( feature );

        // act
        await policy.ApplyAsync( httpContext, candidates );

        // assert
        candidates.IsValidCandidate( 0 ).Should().BeTrue();
        feature.Object.RequestedApiVersion.Should().Be( new ApiVersion( 1, 0 ) );
    }

    [Fact]
    public void get_edges_should_keep_unversioned_endpoint_reachable_from_every_edge()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy();
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var versioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "{a}/{b}" ), 0 )
        {
            DisplayName = "Versioned",
            Metadata = { new ApiVersionMetadata( model, model ) },
        }.Build();
        var unversioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "scalar/scalar.js" ), 0 )
        {
            DisplayName = "Unversioned",
        }.Build();

        // act
        var edges = policy.GetEdges( [versioned, unversioned] );

        // assert
        edges.Should().OnlyContain( edge => edge.Endpoints.Contains( unversioned ) );
    }

    [Fact]
    public void get_edges_should_share_client_error_endpoints()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy();

        // act
        var first = ClientErrorsOf( policy.GetEdges( [NewVersionedEndpoint( "a" )] ) );
        var second = ClientErrorsOf( policy.GetEdges( [NewVersionedEndpoint( "b" )] ) );

        // assert
        first.Should().HaveCount( 6 );
        second.Should().Equal( first, ReferenceEquals );
    }

    [Fact]
    public void get_edges_should_not_add_unversioned_endpoint_to_shared_client_errors()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy();
        var unversioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "b" ), 0 ).Build();
        var expected = ClientErrorsOf( policy.GetEdges( [NewVersionedEndpoint( "a" )] ) );

        // act
        var mixed = policy.GetEdges( [NewVersionedEndpoint( "{b}" ), unversioned] );
        var edges = policy.GetEdges( [NewVersionedEndpoint( "c" )] );

        // assert
        mixed.Should().OnlyContain( edge => edge.Endpoints.Contains( unversioned ) );
        edges.Should().NotContain( edge => edge.Endpoints.Contains( unversioned ) );
        ClientErrorsOf( edges ).Should().Equal( expected, ReferenceEquals );
    }

    [Fact]
    public void get_edges_should_use_new_client_error_endpoints_when_options_change()
    {
        // arrange
        var options = new Mock<IOptions<ApiVersioningOptions>>();
        var policy = new ApiVersionMatcherPolicy(
            ApiVersionParser.Default,
            [],
            options.Object,
            Mock.Of<ILogger<ApiVersionMatcherPolicy>>() );

        options.Setup( o => o.Value ).Returns( new ApiVersioningOptions() );

        var before = ClientErrorsOf( policy.GetEdges( [NewVersionedEndpoint( "a" )] ) );

        options.Setup( o => o.Value ).Returns( new ApiVersioningOptions() { UnsupportedApiVersionStatusCode = 404 } );

        // act
        var after = ClientErrorsOf( policy.GetEdges( [NewVersionedEndpoint( "a" )] ) );

        // assert
        after.Should().NotIntersectWith( before );
        after.Should().Contain( endpoint => endpoint.DisplayName == "404 Unsupported API Version" );
    }

    [Fact]
    public void get_edges_should_share_edge_between_api_versions_with_the_same_endpoints()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy( new() { ApiVersionReader = new QueryStringApiVersionReader() } );
        var endpoint = NewVersionedEndpoint( "a", 1.0, 2.0, 3.0 );

        // act
        var edges = policy.GetEdges( [endpoint] );

        // assert
        edges.Should()
             .ContainSingle( edge => edge.Endpoints.Contains( endpoint ) )
             .Which.State.ToString().Should().Be( "VER: 1.0, 2.0, 3.0" );
        EndpointsFor( policy, edges, "1.0" ).Should().Equal( endpoint );
        EndpointsFor( policy, edges, "2.0" ).Should().Equal( endpoint );
        EndpointsFor( policy, edges, "3.0" ).Should().Equal( endpoint );
        EndpointsFor( policy, edges, "4.0" ).Single().DisplayName.Should().Be( "400 Unsupported API Version" );
    }

    [Fact]
    public void get_edges_should_not_share_edge_between_api_versions_with_different_endpoints()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy( new() { ApiVersionReader = new QueryStringApiVersionReader() } );
        var first = NewVersionedEndpoint( "a", 1.0, 2.0 );
        var second = NewVersionedEndpoint( "{a}", 2.0, 3.0 );

        // act
        var edges = policy.GetEdges( [first, second] );

        // assert
        EndpointsFor( policy, edges, "1.0" ).Should().Equal( first );
        EndpointsFor( policy, edges, "2.0" ).Should().Equal( first, second );
        EndpointsFor( policy, edges, "3.0" ).Should().Equal( second );
    }

    [Fact]
    public void get_edges_should_include_version_neutral_endpoint_with_shared_edge()
    {
        // arrange
        var provider = new Mock<IApiVersionMetadataCollationProvider>();
        var versioned = NewVersionedEndpoint( "a", 1.0, 2.0 );
        var neutral = (RouteEndpoint) new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "{a}" ), 0 )
        {
            Metadata = { ApiVersionMetadata.Neutral },
        }.Build();

        provider.Setup( p => p.Execute( It.IsAny<ApiVersionMetadataCollationContext>() ) )
                .Callback( ( ApiVersionMetadataCollationContext context ) =>
                    context.Results.Add( NewVersionedEndpoint( "b", 1.0, 2.0, 3.0, 4.0 ).Metadata.GetMetadata<ApiVersionMetadata>() ) );

        var policy = new ApiVersionMatcherPolicy(
            ApiVersionParser.Default,
            [provider.Object],
            Options.Create( new ApiVersioningOptions() { ApiVersionReader = new QueryStringApiVersionReader() } ),
            Mock.Of<ILogger<ApiVersionMatcherPolicy>>() );

        // act
        var edges = policy.GetEdges( [versioned, neutral] );

        // assert
        EndpointsFor( policy, edges, "1.0" ).Should().Equal( versioned, neutral );
        EndpointsFor( policy, edges, "2.0" ).Should().Equal( versioned, neutral );
        EndpointsFor( policy, edges, "3.0" ).Should().Equal( neutral );
        EndpointsFor( policy, edges, "4.0" ).Should().Equal( neutral );
        EndpointsFor( policy, edges, default ).Should().Equal( neutral );
    }

    [Fact]
    public void get_edges_should_keep_unversioned_endpoint_reachable_from_shared_edge()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy( new() { ApiVersionReader = new QueryStringApiVersionReader() } );
        var versioned = NewVersionedEndpoint( "{a}", 1.0, 2.0 );
        var unversioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "a" ), 0 ).Build();

        // act
        var edges = policy.GetEdges( [versioned, unversioned] );

        // assert
        EndpointsFor( policy, edges, "1.0" ).Should().Equal( versioned, unversioned );
        EndpointsFor( policy, edges, "2.0" ).Should().Equal( versioned, unversioned );
    }

    [Theory]
    [InlineData( "1.0", HttpStatusCode.OK )]
    [InlineData( "2.0", HttpStatusCode.OK )]
    [InlineData( "3.0", HttpStatusCode.OK )]
    [InlineData( "4.0", HttpStatusCode.BadRequest )]
    public async Task request_should_report_all_api_versions_of_shared_edge( string apiVersion, HttpStatusCode statusCode )
    {
        // arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddApiVersioning( options => options.ReportApiVersions = true );

        await using var app = builder.Build();

        app.NewVersionedApi()
           .MapGet( "/test", () => "test" )
           .HasApiVersion( 1.0 )
           .HasApiVersion( 2.0 )
           .HasApiVersion( 3.0 );

        await app.StartAsync( cancellationToken );

        using var client = app.GetTestClient();

        // act
        var response = await client.GetAsync( new Uri( "/test?api-version=" + apiVersion, UriKind.Relative ), cancellationToken );

        // assert
        response.StatusCode.Should().Be( statusCode );
        response.Headers.GetValues( "api-supported-versions" ).Single().Should().Be( "1.0, 2.0, 3.0" );
    }

    [Fact]
    public void build_jump_table_should_exit_to_unversioned_endpoints()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();

        feature.SetupProperty( f => f.RawRequestedApiVersion, default );
        feature.SetupProperty( f => f.RawRequestedApiVersions, [] );

        // versioning by url segment only reports 404 instead of 400 when the version is unspecified,
        // which exits the node. the unversioned endpoints must be reachable from that destination
        var options = new ApiVersioningOptions()
        {
            ApiVersionReader = new UrlSegmentApiVersionReader(),
        };
        var policy = NewApiVersionMatcherPolicy( options );
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var versioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "{a}/{b}" ), 0 )
        {
            DisplayName = "Versioned",
            Metadata = { new ApiVersionMetadata( model, model ) },
        }.Build();
        var unversioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "scalar/scalar.js" ), 0 )
        {
            DisplayName = "Unversioned",
        }.Build();
        var edges = policy.GetEdges( [versioned, unversioned] );
        var tableEdges = new List<PolicyJumpTableEdge>();

        for ( var i = 0; i < edges.Count; i++ )
        {
            tableEdges.Add( new( edges[i].State, i ) );
        }

        var jumpTable = policy.BuildJumpTable( 42, tableEdges );
        var httpContext = NewHttpContext( feature );

        // act
        var destination = jumpTable.GetDestination( httpContext );

        // assert
        destination.Should().NotBe( 42 );
        edges[destination].Endpoints.Should().Equal( unversioned );
    }

    [Fact]
    public void client_error_endpoint_should_sort_after_unversioned_endpoint()
    {
        // arrange
        var policy = NewApiVersionMatcherPolicy();
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var versioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "{a}/{b}" ), 0 )
        {
            DisplayName = "Versioned",
            Metadata = { new ApiVersionMetadata( model, model ) },
        }.Build();
        var unversioned = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( "scalar/scalar.js" ), 0 )
        {
            DisplayName = "Unversioned",
        }.Build();
        var edges = policy.GetEdges( [versioned, unversioned] );
        var edge = edges.Single( e => e.State.ToString() == "VER: Unspecified" );

        // act
        var clientError = edge.Endpoints.Single( e => e != unversioned );

        // assert
        // the routing system sorts a non-RouteEndpoint ahead of every RouteEndpoint, which would make
        // a client error the highest priority candidate. it must be a RouteEndpoint with the lowest
        // possible order so an endpoint that is not versioned is always selected ahead of it
        clientError.Should()
                   .BeOfType<RouteEndpoint>()
                   .Which.Order.Should().Be( int.MaxValue );
    }

    [Fact]
    public async Task apply_should_not_use_400_endpoint_for_unversioned_candidate()
    {
        // arrange
        var feature = new Mock<IApiVersioningFeature>();

        feature.SetupProperty( f => f.RawRequestedApiVersion, default );
        feature.SetupProperty( f => f.RawRequestedApiVersions, [] );
        feature.SetupProperty( f => f.RequestedApiVersion, default );

        var policy = NewApiVersionMatcherPolicy();
        var model = new ApiVersionModel( new ApiVersion( 1, 0 ) );
        var items = new object[] { new ApiVersionMetadata( model, model ) };
        var versioned = new Endpoint( Limbo, new( items ), "Versioned" );
        var unversioned = new Endpoint( Limbo, new(), "Unversioned" );
        var candidates = new CandidateSet( [versioned, unversioned], [[], []], [0, 1] );
        var httpContext = NewHttpContext( feature );

        // act
        await policy.ApplyAsync( httpContext, candidates );

        // assert
        httpContext.GetEndpoint().Should().BeNull();
        candidates.IsValidCandidate( 1 ).Should().BeTrue();
    }

    private static Task Limbo( HttpContext context ) => Task.CompletedTask;

    private static ApiVersionMatcherPolicy NewApiVersionMatcherPolicy( ApiVersioningOptions options = default ) =>
        new(
            ApiVersionParser.Default,
            [],
            Options.Create( options ?? new() ),
            Mock.Of<ILogger<ApiVersionMatcherPolicy>>() );

    private static HttpContext NewHttpContext(
        Mock<IApiVersioningFeature> apiVersioningFeature,
        IServiceProvider services = default,
        Dictionary<string, StringValues> queryParameters = default )
    {
        var features = new FeatureCollection();
        var request = new Mock<HttpRequest>();
        var response = new Mock<HttpResponse>();
        var httpContext = new Mock<HttpContext>();
        var routingFeature = new Mock<IRoutingFeature>();
        QueryString queryString;
        QueryCollection query;

        if ( queryParameters is null || queryParameters.Count == 0 )
        {
            queryString = QueryString.Empty;
            query = new QueryCollection();
        }
        else
        {
            queryString = QueryString.Create( queryParameters );
            query = new QueryCollection( queryParameters );
        }

        routingFeature.SetupProperty( r => r.RouteData, new RouteData() );
        features.Set( apiVersioningFeature.Object );
        features.Set( routingFeature.Object );
        request.SetupProperty( r => r.Scheme, Uri.UriSchemeHttp );
        request.SetupProperty( r => r.Host, new HostString( "tempuri.org" ) );
        request.SetupProperty( r => r.Path, PathString.Empty );
        request.SetupProperty( r => r.PathBase, PathString.Empty );
        request.SetupProperty( r => r.Query, query );
        request.SetupProperty( r => r.QueryString, queryString );
        request.SetupProperty( r => r.Method, "GET" );
        response.SetupGet( r => r.Headers ).Returns( Mock.Of<IHeaderDictionary>() );
        httpContext.SetupGet( hc => hc.Features ).Returns( features );
        httpContext.SetupGet( hc => hc.Request ).Returns( request.Object );
        httpContext.SetupGet( hc => hc.Response ).Returns( response.Object );

        if ( services is not null )
        {
            httpContext.SetupProperty( hc => hc.RequestServices, services );
        }

        return httpContext.Object;
    }

    private static Mock<IApiVersioningFeature> NewRequestFeature( string apiVersion )
    {
        var feature = new Mock<IApiVersioningFeature>();

        feature.SetupProperty( f => f.RawRequestedApiVersion, apiVersion );
        feature.SetupProperty( f => f.RawRequestedApiVersions, apiVersion is null ? [] : [apiVersion] );

        return feature;
    }

    private static PolicyJumpTable NewJumpTable( ApiVersionMatcherPolicy policy, IReadOnlyList<PolicyNodeEdge> edges ) =>
        policy.BuildJumpTable( 42, [.. edges.Select( ( edge, i ) => new PolicyJumpTableEdge( edge.State, i ) )] );

    private static IReadOnlyList<Endpoint> EndpointsFor(
        ApiVersionMatcherPolicy policy,
        IReadOnlyList<PolicyNodeEdge> edges,
        string apiVersion )
    {
        var httpContext = NewHttpContext( NewRequestFeature( apiVersion ) );
        return edges[NewJumpTable( policy, edges ).GetDestination( httpContext )].Endpoints;
    }

    private static RouteEndpoint NewVersionedEndpoint( string template, params double[] versions )
    {
        var supported = versions.Length == 0 ? [new( 1, 0 )] : versions.Select( version => new ApiVersion( version ) ).ToArray();
        var model = new ApiVersionModel( supported, supported, [], [], [] );
        var builder = new RouteEndpointBuilder( Limbo, RoutePatternFactory.Parse( template ), 0 )
        {
            Metadata = { new ApiVersionMetadata( model, model ) },
        };

        return (RouteEndpoint) builder.Build();
    }

    private static Endpoint[] ClientErrorsOf( IReadOnlyList<PolicyNodeEdge> edges ) =>
    [
        .. edges.SelectMany( edge => edge.Endpoints )
                .Where( endpoint => endpoint is RouteEndpoint { Order: int.MaxValue } ),
    ];
}