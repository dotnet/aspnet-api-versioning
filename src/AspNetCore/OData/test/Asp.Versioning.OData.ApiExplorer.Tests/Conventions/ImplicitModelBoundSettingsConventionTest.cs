// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.Conventions;

using Asp.Versioning.Simulators.Models;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OData.ModelBuilder;

public class ImplicitModelBoundSettingsConventionTest
{
    [Fact]
    public async Task apply_to_should_support_concurrent_use()
    {
        // arrange
        const int Concurrency = 8;
        var cancellationToken = TestContext.Current.CancellationToken;
        var descriptions = typeof( object ).Assembly
                                           .GetExportedTypes()
                                           .Where( type => !type.ContainsGenericParameters )
                                           .Select( NewApiDescription )
                                           .ToArray();
        var convention = new ImplicitModelBoundSettingsConvention();
        using var barrier = new Barrier( Concurrency );

        void ApplyToAll()
        {
            barrier.SignalAndWait( cancellationToken );

            for ( var i = 0; i < descriptions.Length; i++ )
            {
                convention.ApplyTo( descriptions[i] );
            }
        }

        // act
        var applyTo = () => Task.WhenAll(
            Enumerable.Range( 0, Concurrency )
                      .Select( _ => Task.Factory.StartNew(
                          ApplyToAll,
                          cancellationToken,
                          TaskCreationOptions.LongRunning,
                          TaskScheduler.Default ) ) );

        // assert
        await applyTo.Should().NotThrowAsync();
    }

    [Fact]
    public void apply_should_not_observe_types_added_before_model_is_created()
    {
        // arrange
        var convention = new ImplicitModelBoundSettingsConvention();
        var builder = new ODataConventionModelBuilder();

        builder.EntitySet<Order>( "Orders" );
        convention.ApplyTo( NewApiDescription( typeof( Order ) ) );
        convention.ApplyTo( NewApiDescription( typeof( Book ) ) );
        convention.Apply( builder, ApiVersion.Default, default );

        // simulates another thread exploring the same type before the deferred registration occurs
        convention.ApplyTo( NewApiDescription( typeof( Order ) ) );

        // act
        var model = builder.GetEdmModel();

        // assert
        model.SchemaElements.Select( element => element.Name )
             .Should()
             .Contain( [nameof( Order ), nameof( Book )] );
    }

    private static ApiDescription NewApiDescription( Type type ) => new()
    {
        ActionDescriptor = new ActionDescriptor(),
        SupportedResponseTypes = { new ApiResponseType() { Type = type, StatusCode = 200 } },
    };
}