// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi.Transformers;

using Asp.Versioning.OpenApi.Simulators;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Nodes;

public class UnboundRouteParameterTest
{
    [Fact]
    public async Task document_should_include_route_parameter_not_bound_by_action()
    {
        // arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = NewApplication();

        await app.StartAsync( cancellationToken );

        using var client = app.GetTestClient();

        // act
        var document = await client.GetFromJsonAsync<JsonNode>( "/openapi/v1.json", cancellationToken );

        // assert
        var parameters = document!["paths"]!["/api/tenants/{tenant}/things/{id}"]!["get"]!["parameters"]!.AsArray();
        var tenant = parameters.Single( p => p!["name"]!.GetValue<string>() == "tenant" );
        var id = parameters.Single( p => p!["name"]!.GetValue<string>() == "id" );

        tenant!["in"]!.GetValue<string>().Should().Be( "path" );
        ( tenant["description"]?.GetValue<string>() ).Should().BeNullOrEmpty();
        id!["description"]!.GetValue<string>().Should().Be( "The thing identifier." );
    }

    private static WebApplication NewApplication()
    {
        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddControllers()
                        .ConfigureApplicationPartManager( m =>
                        {
                            m.ApplicationParts.Clear();
                            m.FeatureProviders.Add( new TenantsControllerFeatureProvider() );
                        } );
        builder.Services.AddApiVersioning()
                        .AddMvc()
                        .AddApiExplorer( options => options.GroupNameFormat = "'v'VVV" )
                        .AddOpenApi();

        var app = builder.Build();

        app.MapControllers();
        app.MapOpenApi().WithDocumentPerVersion();

        return app;
    }

    private sealed class TenantsControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature( IEnumerable<ApplicationPart> parts, ControllerFeature feature ) =>
            feature.Controllers.Add( typeof( TenantsController ).GetTypeInfo() );
    }
}