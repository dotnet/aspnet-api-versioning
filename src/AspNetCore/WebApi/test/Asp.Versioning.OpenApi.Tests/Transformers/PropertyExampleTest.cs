// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi.Transformers;

using Asp.Versioning.OpenApi.Simulators;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

public class PropertyExampleTest
{
    [Theory]
    [InlineData( OpenApiSpecVersion.OpenApi3_0 )]
    [InlineData( OpenApiSpecVersion.OpenApi3_1 )]
    [InlineData( OpenApiSpecVersion.OpenApi3_2 )]
    public async Task property_examples_should_be_included_in_document( OpenApiSpecVersion version )
    {
        // arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = NewApplication( version );

        await app.StartAsync( cancellationToken );

        using var client = app.GetTestClient();

        // act
        var document = await client.GetFromJsonAsync<JsonNode>( "/openapi/v1.json", cancellationToken );

        // assert
        var properties = PropertiesOf( document );

        ExampleOf( properties, "text", version )!.ToJsonString().Should().Be( "\"John Doe\"" );
        ExampleOf( properties, "postalCode", version )!.ToJsonString().Should().Be( "\"98052\"" );
        ExampleOf( properties, "number", version )!.ToJsonString().Should().Be( "42" );
        ExampleOf( properties, "quoted", version )!.GetValue<string>().Should().Be( "say \"hi\"" );
        ExampleOf( properties, "path", version )!.GetValue<string>().Should().Be( @"C:\temp" );
        ExampleOf( properties, "none", version ).Should().BeNull();
    }

    [Fact]
    public async Task referenced_property_example_should_be_included_in_document()
    {
        // arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var expected = JsonNode.Parse( """[{"userName":"Jane Doe","email":"jane.doe@example.com"}]""" );
        await using var app = NewApplication( OpenApiSpecVersion.OpenApi3_1 );

        await app.StartAsync( cancellationToken );

        using var client = app.GetTestClient();

        // act
        var document = await client.GetFromJsonAsync<JsonNode>( "/openapi/v1.json", cancellationToken );

        // assert
        var user = PropertiesOf( document )["user"]!;

        user["$ref"].Should().NotBeNull();
        JsonNode.DeepEquals( user["examples"], expected ).Should().BeTrue();
    }

    private static JsonNode PropertiesOf( JsonNode document ) =>
        document!["components"]!["schemas"]![nameof( Exemplified )]!["properties"]!;

    // only the singular form exists in OpenAPI 3.0
    private static JsonNode ExampleOf( JsonNode properties, string name, OpenApiSpecVersion version ) =>
        version == OpenApiSpecVersion.OpenApi3_0
        ? properties[name]!["example"]
        : properties[name]!["examples"]?[0];

    private static WebApplication NewApplication( OpenApiSpecVersion version )
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddApiVersioning()
                        .AddApiExplorer( options => options.GroupNameFormat = "'v'VVV" )
                        .AddOpenApi( options => options.Document.OpenApiVersion = version );

        // keep controllers declared elsewhere in this assembly out of the document
        builder.Services.AddMvcCore().ConfigureApplicationPartManager( m => m.ApplicationParts.Clear() );

        var app = builder.Build();

        app.NewVersionedApi( "Test" )
           .MapGet( "/test", () => new Exemplified() )
           .HasApiVersion( 1.0 );
        app.MapOpenApi();

        return app;
    }
}