// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable CA2007 // Consider calling ConfigureAwait on the awaited task

using Asp.Versioning.OpenApi;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

var stackTraceSupported = !AppContext.TryGetSwitch( "System.Diagnostics.StackTrace.IsSupported", out var enabled ) || enabled;
var failures = new List<string>();

Console.WriteLine( $"Native: {!RuntimeFeature.IsDynamicCodeCompiled}, StackTraceSupport: {stackTraceSupported}" );

var builder = WebApplication.CreateSlimBuilder( args );

builder.WebHost.UseUrls( "http://127.0.0.1:0" );
builder.Services.ConfigureHttpJsonOptions(
    options => options.SerializerOptions.TypeInfoResolverChain.Insert( 0, CatalogJsonContext.Default ) );
builder.Services.AddApiVersioning()
                .AddApiExplorer( options => options.GroupNameFormat = "'v'VVV" )
                .AddOpenApi();

await using var app = builder.Build();
var api = app.NewVersionedApi( "Catalog" ).MapGroup( "/catalog" ).HasApiVersion( 1.0 ).HasApiVersion( 2.0 );

api.MapGet( "/", () => new List<Catalog>() );
api.MapGet( "/all", () => Array.Empty<Catalog>() );
api.MapGet( "/{id:int}", ( int id ) => new Catalog() { Id = id } );
api.MapPost( "/", ( Catalog catalog ) => catalog );
app.MapOpenApi();

await app.StartAsync();

using var client = new HttpClient() { BaseAddress = new( app.Urls.First() ) };
var v1 = await GetSchemasAsync( "v1" );
var v2 = await GetSchemasAsync( "v2" );

await app.StopAsync();

VerifyMembers( v1, "v1", nameof( Catalog ), "id", "publisher", "items", "tags" );
VerifyMembers( v1, "v1", nameof( Publisher ), "name" );
VerifyMembers( v1, "v1", nameof( Item ), "number" );
VerifyMembers( v1, "v1", nameof( Tag ), "text" );
VerifyMembers( v2, "v2", nameof( Catalog ), "id", "publisher", "items", "tags", "notes" );
VerifyMembers( v2, "v2", nameof( Publisher ), "name", "country" );
VerifyMembers( v2, "v2", nameof( Item ), "number", "discount" );
VerifyMembers( v2, "v2", nameof( Tag ), "text", "rank" );
VerifyComments( v1, "v1" );
VerifyComments( v2, "v2" );

foreach ( var failure in failures )
{
    Console.WriteLine( $"FAILED: {failure}" );
}

Console.WriteLine( failures.Count == 0 ? "Passed" : $"{failures.Count} failure(s)" );

return failures.Count == 0 ? 0 : 1;

async Task<JsonNode> GetSchemasAsync( string name )
{
    using var response = await client.GetAsync( new Uri( $"/openapi/{name}.json", UriKind.Relative ) );
    var content = await response.Content.ReadAsStringAsync();

    if ( !response.IsSuccessStatusCode )
    {
        failures.Add( $"{name}: the document returned {(int) response.StatusCode}" );
        return default;
    }

    return JsonNode.Parse( content )?["components"]?["schemas"];
}

void VerifyMembers( JsonNode schemas, string name, string schema, params string[] expected )
{
    var actual = schemas?[schema]?["properties"]?.AsObject().Select( property => property.Key ) ?? [];

    if ( !actual.Order( StringComparer.Ordinal ).SequenceEqual( expected.Order( StringComparer.Ordinal ) ) )
    {
        failures.Add( $"{name}: expected {schema} to have '{string.Join( ", ", expected )}', but found '{string.Join( ", ", actual )}'" );
    }
}

void VerifyComments( JsonNode schemas, string name )
{
    var description = schemas?[nameof( Catalog )]?["description"]?.GetValue<string>();

    if ( description != "Represents a catalog." )
    {
        failures.Add( $"{name}: expected the XML comments for {nameof( Catalog )}, but found '{description}'" );
    }
}