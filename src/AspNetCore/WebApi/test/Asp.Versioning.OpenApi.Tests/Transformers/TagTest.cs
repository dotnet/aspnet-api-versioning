// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi.Transformers;

using Asp.Versioning.OpenApi.Simulators;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Nodes;

[AssumeCulture( "en-US" )]
public class TagTest
{
    private const string Deprecated = "The API was deprecated on 1/1/2020.";
    private const string Sunset = "The API was sunset on 1/1/2021.";

    [Fact]
    public async Task tag_should_describe_policies_by_api_name()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options =>
            {
                options.Policies.Deprecate( "Core" )
                                .Effective( 2020, 1, 1 )
                                .Link( "http://tempuri.org/deprecated" )
                                    .Title( "Deprecated" )
                                    .Type( "text/html" );
                options.Policies.Sunset( "Core", 1.0 )
                                .Effective( 2021, 1, 1 )
                                .Link( "http://tempuri.org/sunset" )
                                    .Title( "Sunset" )
                                    .Type( "text/html" );
            },
            MapCoreAndOther );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        var core = Tag( document, "Core" );
        var links = core["x-api-versioning"]!["links"]!.AsArray();

        Description( core ).Should().Be(
            $"{Deprecated} {Sunset}\n\n### Links\n\n- [Deprecated](http://tempuri.org/deprecated)\n- [Sunset](http://tempuri.org/sunset)" );
        links.Select( link => link!["url"]!.GetValue<string>() )
             .Should()
             .Equal( "http://tempuri.org/deprecated", "http://tempuri.org/sunset" );
        Tag( document, "Other" ).Select( property => property.Key ).Should().Equal( "name" );
        Description( document["info"]! ).Should().BeNullOrEmpty();
        document["x-api-versioning"].Should().BeNull();
    }

    [Fact]
    public async Task tag_should_describe_policies_with_formatted_group_name()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options => options.Policies.Deprecate( "Core", 1.0 ).Effective( 2020, 1, 1 ),
            app =>
            {
                var core = app.NewVersionedApi( "Core" );

                core.MapGet( "/core", () => 1 ).WithGroupName( "Core" ).HasApiVersion( 1.0 );
                core.MapGet( "/core", () => 2 ).WithGroupName( "Core" ).HasApiVersion( 2.0 );
            } );

        // act
        var v1 = await GetDocumentAsync( app, "core-v1" );
        var v2 = await GetDocumentAsync( app, "core-v2" );

        // assert
        Description( Tag( v1, "Core" ) ).Should().Be( Deprecated );
        Description( Tag( v2, "Core" ) ).Should().BeNull();
    }

    [Fact]
    public async Task tag_should_not_repeat_policies_of_document()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options =>
            {
                options.Policies.Deprecate( 1.0 )
                                .Effective( 2020, 1, 1 )
                                .Link( "http://tempuri.org/deprecated" )
                                    .Type( "text/html" );
                options.Policies.Sunset( "Core" ).Effective( 2021, 1, 1 );
            },
            app =>
            {
                app.NewVersionedApi( "Core" ).MapGet( "/core", () => 1 ).HasDeprecatedApiVersion( 1.0 );
                app.NewVersionedApi( "Other" ).MapGet( "/other", () => 1 ).HasApiVersion( 1.0 );
            } );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        Description( document["info"]! ).Should().StartWith( Deprecated );
        Description( Tag( document, "Core" ) ).Should().Be( Sunset );
        Tag( document, "Core" )["x-api-versioning"].Should().BeNull();
        Tag( document, "Other" ).Select( property => property.Key ).Should().Equal( "name" );
    }

    [Fact]
    public async Task tag_should_describe_different_policy_with_same_content_as_document()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options =>
            {
                options.Policies.Deprecate( 1.0 ).Effective( 2020, 1, 1 );
                options.Policies.Deprecate( "Core", 1.0 ).Effective( 2020, 1, 1 );
            },
            MapCoreAndOther );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        Description( document["info"]! ).Should().Be( Deprecated );
        Description( Tag( document, "Core" ) ).Should().Be( Deprecated );
        Description( Tag( document, "Other" ) ).Should().BeNull();
    }

    [Fact]
    public async Task tag_should_describe_deprecated_api_without_policy()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            _ => { },
            app =>
            {
                app.NewVersionedApi( "Core" ).MapGet( "/core", () => 1 ).HasDeprecatedApiVersion( 1.0 );
                app.NewVersionedApi( "Other" ).MapGet( "/other", () => 1 ).HasApiVersion( 1.0 );
            } );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        Description( Tag( document, "Core" ) ).Should().Be( "The API is deprecated." );
        Description( Tag( document, "Other" ) ).Should().BeNull();
    }

    [Fact]
    public async Task tag_should_not_describe_policies_when_shared_by_different_apis()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options => options.Policies.Sunset( "Core" ).Effective( 2021, 1, 1 ),
            app =>
            {
                app.NewVersionedApi( "Core" )
                   .MapGet( "/core", () => 1 )
                   .HasApiVersion( 1.0 )
                   .WithTags( "Core", "Shared" );
                app.NewVersionedApi( "Other" )
                   .MapGet( "/other", () => 1 )
                   .HasApiVersion( 1.0 )
                   .WithTags( "Shared" );
            } );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        Description( Tag( document, "Core" ) ).Should().Be( Sunset );
        Description( Tag( document, "Shared" ) ).Should().BeNull();
    }

    [Fact]
    public async Task tag_should_describe_policies_after_xml_comments()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options => options.Policies.Sunset( "Inventory" ).Effective( 2021, 1, 1 ),
            app => app.MapControllers() );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        document["tags"]!.AsArray().Should().ContainSingle();
        Description( Tag( document, "Inventory" ) )
            .Should()
            .Be( $"Manages inventory.\n\nQuantities are updated nightly. {Sunset}" );
    }

    [Theory]
    [InlineData( "en" )]
    [InlineData( "en", "fr-CA" )]
    public async Task link_extension_should_include_languages( params string[] languages )
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options =>
            {
                var link = options.Policies.Sunset( 1.0 ).Link( "http://tempuri.org/sunset" );

                foreach ( var language in languages )
                {
                    link.Language( language );
                }
            },
            MapCoreAndOther );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        document["x-api-versioning"]!["links"]![0]!["lang"]!.AsArray()
            .Select( language => language!.GetValue<string>() )
            .Should()
            .Equal( languages );
    }

    [Fact]
    public async Task parameter_should_include_default_value_with_special_characters()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            _ => { },
            app =>
            {
                var api = app.NewVersionedApi( "Core" );

                api.MapGet( "/path", ( string value = @"C:\temp" ) => value ).HasApiVersion( 1.0 );
                api.MapGet( "/quote", ( string value = "\"a\"" ) => value ).HasApiVersion( 1.0 );
            } );

        // act
        var document = await GetDocumentAsync( app );

        // assert
        DefaultValue( document, "/path" ).Should().Be( @"C:\temp" );
        DefaultValue( document, "/quote" ).Should().Be( "\"a\"" );

        static string DefaultValue( JsonNode document, string path ) =>
            document["paths"]![path]!["get"]!["parameters"]!.AsArray()
                .Single( parameter => parameter!["name"]!.GetValue<string>() == "value" )!["schema"]!["enum"]![0]!
                .GetValue<string>();
    }

    private static void MapCoreAndOther( WebApplication app )
    {
        var core = app.NewVersionedApi( "Core" );

        core.MapGet( "/core", () => 1 ).HasApiVersion( 1.0 );
        core.MapPost( "/core", () => 1 ).HasApiVersion( 1.0 );
        app.NewVersionedApi( "Other" ).MapGet( "/other", () => 1 ).HasApiVersion( 1.0 );
    }

    private static async Task<WebApplication> NewApplicationAsync(
        Action<ApiVersioningOptions> configure,
        Action<WebApplication> map )
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddControllers()
                        .ConfigureApplicationPartManager( m =>
                        {
                            m.ApplicationParts.Clear();
                            m.FeatureProviders.Add( new InventoryControllerFeatureProvider() );
                        } );
        builder.Services.AddApiVersioning( configure )
                        .AddMvc()
                        .AddApiExplorer( options =>
                        {
                            options.GroupNameFormat = "'v'VVV";
                            options.FormatGroupName = ( group, version ) => $"{group}-{version}";
                        } )
                        .AddOpenApi();

        var app = builder.Build();

        map( app );
        app.MapOpenApi().WithDocumentPerVersion();
        await app.StartAsync( TestContext.Current.CancellationToken );

        return app;
    }

    private static async Task<JsonNode> GetDocumentAsync( WebApplication app, string name = "v1" )
    {
        using var client = app.GetTestClient();
        return await client.GetFromJsonAsync<JsonNode>( $"/openapi/{name}.json", TestContext.Current.CancellationToken );
    }

    private static JsonObject Tag( JsonNode document, string name ) =>
        document["tags"]!.AsArray().Single( tag => tag!["name"]!.GetValue<string>() == name )!.AsObject();

    private static string Description( JsonNode node ) =>
        node["description"]?.GetValue<string>().ReplaceLineEndings( "\n" );

    private sealed class InventoryControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature( IEnumerable<ApplicationPart> parts, ControllerFeature feature ) =>
            feature.Controllers.Add( typeof( InventoryController ).GetTypeInfo() );
    }
}