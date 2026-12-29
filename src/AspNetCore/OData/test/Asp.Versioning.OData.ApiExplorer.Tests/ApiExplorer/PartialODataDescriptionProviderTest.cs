// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.ApiExplorer;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Reflection;

public class PartialODataDescriptionProviderTest
{
    [Fact]
    public async Task api_descriptions_should_be_the_same_when_explored_concurrently()
    {
        // arrange
        const int Attempts = 10;
        const int Concurrency = 8;
        var cancellationToken = TestContext.Current.CancellationToken;
        var expected = Describe( NewProvider() );
        var actual = new List<string[]>();

        // act
        for ( var i = 0; i < Attempts; i++ )
        {
            // the descriptions are cached once they have been successfully explored, so only the first use is of interest
            var provider = NewProvider();
            using var barrier = new Barrier( Concurrency );

            string[] Explore()
            {
                barrier.SignalAndWait( cancellationToken );
                return Describe( provider );
            }

            var explorations = Enumerable.Range( 0, Concurrency )
                                         .Select( _ => Task.Factory.StartNew(
                                             Explore,
                                             cancellationToken,
                                             TaskCreationOptions.LongRunning,
                                             TaskScheduler.Default ) );

            actual.AddRange( await Task.WhenAll( explorations ) );
        }

        // assert
        expected.Should().HaveCount( TestControllers.Types.Length * 2 );
        actual.Should().OnlyContain( descriptions => descriptions.SequenceEqual( expected ) );
    }

    [Fact]
    public void exploring_apis_should_not_change_actions()
    {
        // arrange
        using var app = NewApplication();
        var actions = app.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items;
        var expected = actions.Select( action => action.EndpointMetadata.ToArray() ).ToArray();

        // act
        Describe( app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>() );

        // assert
        var actual = actions.Select( action => action.EndpointMetadata.ToArray() ).ToArray();

        for ( var i = 0; i < expected.Length; i++ )
        {
            actual[i].Should().Equal( expected[i] );
        }
    }

    [Fact]
    public async Task actions_should_handle_requests_when_apis_are_explored_first()
    {
        // arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = NewApplication();

        // the endpoints are created from the actions the first time that they are used
        Describe( app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>() );
        await app.StartAsync( cancellationToken );

        using var client = app.GetTestClient();

        // act
        var response = await client.GetAsync( new Uri( "/test0x?api-version=1.0", UriKind.Relative ), cancellationToken );

        // assert
        response.StatusCode.Should().Be( HttpStatusCode.OK );
    }

    private static string[] Describe( IApiDescriptionGroupCollectionProvider provider ) =>
    [
        .. from description in provider.ApiDescriptionGroups.Items.SelectMany( g => g.Items )
           let parameters = description.ParameterDescriptions.Select( p => $"{p.Name}: {p.ModelMetadata?.Description}" )
           let text = $"{description.GroupName} {description.RelativePath} [{string.Join( "; ", parameters )}]"
           orderby text
           select text,
    ];

    private static IApiDescriptionGroupCollectionProvider NewProvider() =>
        NewApplication().Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>();

    private static WebApplication NewApplication()
    {
        var builder = WebApplication.CreateBuilder();
        var controllers = new TestControllers();

        builder.WebHost.UseTestServer();
        builder.Services.AddControllers( options => options.Conventions.Add( controllers ) )
                        .AddOData()
                        .ConfigureApplicationPartManager( manager =>
                        {
                            manager.ApplicationParts.Clear();
                            manager.FeatureProviders.Add( controllers );
                        } );
        builder.Services.AddApiVersioning().AddODataApiExplorer();

        var app = builder.Build();

        app.MapControllers();

        return app;
    }

    // creates enough distinct controllers and models for concurrent explorations to overlap
    private sealed class TestControllers : IApplicationFeatureProvider<ControllerFeature>, IControllerModelConvention
    {
        private static readonly Type[] Arguments =
        [
            typeof( bool ), typeof( byte ), typeof( char ), typeof( decimal ), typeof( double ), typeof( short ),
            typeof( int ), typeof( long ), typeof( float ), typeof( string ),
        ];

        internal static readonly TypeInfo[] Types =
        [
            .. from first in Arguments
               from second in Arguments
               select typeof( TestController<,> ).MakeGenericType( first, second ).GetTypeInfo(),
        ];

        public void PopulateFeature( IEnumerable<ApplicationPart> parts, ControllerFeature feature )
        {
            for ( var i = 0; i < Types.Length; i++ )
            {
                feature.Controllers.Add( Types[i] );
            }
        }

        public void Apply( ControllerModel controller )
        {
            // trailing numbers are removed from controller names, which would make all of the names the same
            var name = "Test" + Array.IndexOf( Types, controller.ControllerType ) + 'x';

            controller.ControllerName = name;
            controller.Selectors[0].AttributeRouteModel = new() { Template = name };
        }
    }

#pragma warning disable CA1812 // created through reflection

    [ApiController]
    [ApiVersion( 1.0 )]
    [ApiVersion( 2.0 )]
    [Route( "[controller]" )]
    private sealed class TestController<T1, T2> : ControllerBase
    {
        [HttpGet]
        [EnableQuery( MaxOrderByNodeCount = 3, MaxExpansionDepth = 2 )]
        public ActionResult<IEnumerable<TestModel<T1, T2>>> Get( ODataQueryOptions<TestModel<T1, T2>> options ) => Ok();
    }

    private sealed class TestModel<T1, T2>
    {
        public int Id { get; set; }

        public string Name { get; set; }
    }
}