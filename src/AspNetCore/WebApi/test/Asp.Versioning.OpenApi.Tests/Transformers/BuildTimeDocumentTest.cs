// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable CA1812 // Avoid uninstantiated internal classes

namespace Asp.Versioning.OpenApi.Transformers;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System.Text.Json.Nodes;

public class BuildTimeDocumentTest
{
    [Fact]
    public async Task operation_transformer_should_create_schema()
    {
        // arrange
        var schema = default( OpenApiSchema );
        await using var app = await NewApplicationAsync(
            options => options.AddOperationTransformer(
                async ( _, context, cancellationToken ) =>
                    schema = await context.GetOrCreateSchemaAsync( typeof( Widget ), cancellationToken: cancellationToken ) ) );

        // act
        await GenerateAsync( app );

        // assert
        schema!.Properties.Should().ContainKey( "name" );
    }

    [Fact]
    public async Task document_transformer_should_create_schema()
    {
        // arrange
        await using var app = await NewApplicationAsync(
            options => options.AddDocumentTransformer(
                async ( document, context, cancellationToken ) =>
                    document.AddComponent(
                        nameof( Widget ),
                        await context.GetOrCreateSchemaAsync( typeof( Widget ), cancellationToken: cancellationToken ) ) ) );

        // act
        var document = await GenerateAsync( app );

        // assert
        document["components"]!["schemas"]![nameof( Widget )]!["properties"]!["name"].Should().NotBeNull();
    }

    [Fact]
    public async Task transformer_should_use_scoped_service_disposed_with_document()
    {
        // arrange
        var services = new List<ScopedService>();
        await using var app = await NewApplicationAsync(
            options => options.AddDocumentTransformer(
                ( _, context, _ ) =>
                {
                    var service = context.ApplicationServices.GetRequiredService<ScopedService>();

                    service.Disposed.Should().BeFalse();
                    services.Add( service );
                    return Task.CompletedTask;
                } ) );

        // act
        await GenerateAsync( app );
        await GenerateAsync( app );

        // assert
        services.Should().HaveCount( 2 ).And.OnlyHaveUniqueItems().And.OnlyContain( service => service.Disposed );
    }

    private static async Task<WebApplication> NewApplicationAsync( Action<OpenApiOptions> configure )
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddScoped<ScopedService>();
        builder.Services.AddApiVersioning()
                        .AddApiExplorer( options => options.GroupNameFormat = "'v'VVV" )
                        .AddOpenApi( options => configure( options.Document ) );

        var app = builder.Build();

        app.MapOpenApi().WithDocumentPerVersion();
        app.NewVersionedApi().MapGet( "/test", () => "test" ).HasApiVersion( 1.0 );

        await app.StartAsync( TestContext.Current.CancellationToken );

        return app;
    }

    // build-time tools, such as Microsoft.Extensions.ApiDescription.Server, resolve and invoke this internal service
    // rather than request the document over HTTP
    private static async Task<JsonNode> GenerateAsync( WebApplication app )
    {
        var type = typeof( OpenApiOptions ).Assembly.GetType( "Microsoft.Extensions.ApiDescriptions.IDocumentProvider", throwOnError: true )!;
        var generate = type.GetMethod( "GenerateAsync", [typeof( string ), typeof( TextWriter )] )!;
        using var writer = new StringWriter();

        await (Task) generate.Invoke( app.Services.GetRequiredService( type ), ["v1", writer] )!;

        return JsonNode.Parse( writer.ToString() )!;
    }

    private sealed class Widget
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed class ScopedService : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}