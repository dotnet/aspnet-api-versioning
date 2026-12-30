// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

public class MemberVisibilityTest
{
    [Fact]
    public void aot_switches_should_be_configured()
    {
        // arrange
        const string Switch = "Microsoft.AspNetCore.Mvc.ApiExplorer.IsEnhancedModelMetadataSupported";

        // act
        var configured = AppContext.TryGetSwitch( Switch, out var enabled );

        // assert
        configured.Should().BeTrue();
        enabled.Should().BeFalse();
        RuntimeFeature.IsDynamicCodeSupported.Should().BeFalse();
    }

    [Fact]
    public Task response_should_only_describe_members_visible_to_api_version() =>
        ShouldOnlyDescribeVisibleMembers( api => api.MapGet( "/", () => new Catalog() ) );

    [Fact]
    public Task list_response_should_only_describe_members_visible_to_api_version() =>
        ShouldOnlyDescribeVisibleMembers( api => api.MapGet( "/", () => new List<Catalog>() ) );

    [Fact]
    public Task enumerable_response_should_only_describe_members_visible_to_api_version() =>
        ShouldOnlyDescribeVisibleMembers( api => api.MapGet( "/", () => Enumerable.Empty<Catalog>() ) );

    [Fact]
    public Task array_response_should_only_describe_members_visible_to_api_version() =>
        ShouldOnlyDescribeVisibleMembers( api => api.MapGet( "/", () => Array.Empty<Catalog>() ) );

    [Fact]
    public Task request_body_should_only_describe_members_visible_to_api_version() =>
        ShouldOnlyDescribeVisibleMembers( api => api.MapPost( "/", ( Catalog catalog ) => { } ) );

    private static async Task ShouldOnlyDescribeVisibleMembers( Action<IEndpointRouteBuilder> map )
    {
        // arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = NewApplication( map );

        await app.StartAsync( cancellationToken );

        using var client = app.GetTestClient();

        // act
        var v1 = await client.GetFromJsonAsync<JsonNode>( "/openapi/v1.json", cancellationToken );
        var v2 = await client.GetFromJsonAsync<JsonNode>( "/openapi/v2.json", cancellationToken );

        // assert
        MembersOf( v1, nameof( Catalog ) ).Should().BeEquivalentTo( "id", "publisher", "items", "tags" );
        MembersOf( v1, nameof( Publisher ) ).Should().BeEquivalentTo( "name" );
        MembersOf( v1, nameof( Item ) ).Should().BeEquivalentTo( "number" );
        MembersOf( v1, nameof( Tag ) ).Should().BeEquivalentTo( "text" );
        MembersOf( v2, nameof( Catalog ) ).Should().BeEquivalentTo( "id", "publisher", "items", "tags", "notes" );
        MembersOf( v2, nameof( Publisher ) ).Should().BeEquivalentTo( "name", "country" );
        MembersOf( v2, nameof( Item ) ).Should().BeEquivalentTo( "number", "discount" );
        MembersOf( v2, nameof( Tag ) ).Should().BeEquivalentTo( "text", "rank" );
    }

    private static WebApplication NewApplication( Action<IEndpointRouteBuilder> map )
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddApiVersioning()
                        .AddApiExplorer( options => options.GroupNameFormat = "'v'VVV" )
                        .AddOpenApi();

        var app = builder.Build();

        map( app.NewVersionedApi( "Catalog" ).MapGroup( "/catalog" ).HasApiVersion( 1.0 ).HasApiVersion( 2.0 ) );
        app.MapOpenApi().WithDocumentPerVersion();

        return app;
    }

    private static IEnumerable<string> MembersOf( JsonNode document, string schema ) =>
        document!["components"]!["schemas"]![schema]!["properties"]!.AsObject().Select( p => p.Key );
}