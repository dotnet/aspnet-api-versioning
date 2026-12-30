// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable IDE0130

namespace Microsoft.Extensions.DependencyInjection;

using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Asp.Versioning.OpenApi;
using Asp.Versioning.OpenApi.Configuration;
using Asp.Versioning.OpenApi.Reflection;
using Asp.Versioning.OpenApi.Transformers;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Reflection;
using System.Runtime.CompilerServices;
using static Microsoft.Extensions.DependencyInjection.ServiceDescriptor;
using EM = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions;

/// <summary>
/// Provides OpenAPI specific extension methods for <see cref="IApiVersioningBuilder"/>.
/// </summary>
[CLSCompliant( false )]
public static class IApiVersioningBuilderExtensions
{
    extension( IApiVersioningBuilder builder )
    {
        /// <summary>
        /// Adds OpenAPI support for API versioning.
        /// </summary>
        /// <returns>The original <see cref="IApiVersioningBuilder">builder</see>.</returns>
        public IApiVersioningBuilder AddOpenApi()
        {
            ArgumentNullException.ThrowIfNull( builder );

            AddOpenApiServices( builder, GetAssemblies( RuntimeFeature.IsDynamicCodeSupported ? Assembly.GetCallingAssembly() : default ) );

            return builder;
        }

        /// <summary>
        /// Adds OpenAPI support for API versioning.
        /// </summary>
        /// <param name="configureOptions">The function used to configure the
        /// <see cref="VersionedOpenApiOptions">versioned OpenAPI options</see>.</param>
        /// <returns>The original <see cref="IApiVersioningBuilder">builder</see>.</returns>
        public IApiVersioningBuilder AddOpenApi( Action<VersionedOpenApiOptions> configureOptions )
        {
            ArgumentNullException.ThrowIfNull( builder );

            AddOpenApiServices( builder, GetAssemblies( RuntimeFeature.IsDynamicCodeSupported ? Assembly.GetCallingAssembly() : default ) );
            builder.Services.Configure( configureOptions );

            return builder;
        }
    }

    [UnconditionalSuppressMessage( "ILLink", "IL2026" )]
    private static void AddOpenApiServices( IApiVersioningBuilder builder, Assembly[] assemblies )
    {
        builder.AddApiExplorer();

        var services = builder.Services;

        services.AddTransient( NewRequestServices );
        services.Add( Singleton( Type.IDocumentProvider, ResolveDocumentProvider ) );
        services.AddSingleton<VersionedOpenApiOptionsFactory>();
        services.TryAddEnumerable( Transient<IPostConfigureOptions<OpenApiOptions>, ConfigureOpenApiOptions>() );
        services.TryAdd( Singleton<IOptionsFactory<VersionedOpenApiOptions>>( EM.GetRequiredService<VersionedOpenApiOptionsFactory> ) );
        services.AddTransient( sp => new XmlCommentsFile( assemblies, sp.GetRequiredService<IHostEnvironment>() ) );
        services.TryAddTransient( sp => new XmlCommentsTransformer( sp.GetRequiredService<XmlCommentsFile>() ) );
        services.TryAddTransient<GrpcWellKnownTypeSchemaTransformer>();

        if ( GetJsonConfiguration() is { } descriptor )
        {
            services.TryAddEnumerable( descriptor );
        }
    }

    // NOTE: The calling assembly must be captured at the call site that invokes AddOpenApi. In 99% of the cases that
    // should be the entry point to the application. It is technically possible to be invoked from some other assembly -
    // perhaps another extension library. If that were to happen, that library must resolve the path on its own and
    // register another XmlCommentsTransformer with the resolved path
    //
    // Assembly.GetCallingAssembly is not supported by native AOT in .NET 10, so only the entry assembly is used
    //
    // TODO: native AOT supports Assembly.GetCallingAssembly in .NET 11 when StackTrace.IsSupported is true. the property
    // is internal, but the 'System.Diagnostics.StackTrace.IsSupported' switch can be tested. it is supported when unset
    private static Assembly[] GetAssemblies( Assembly? callingAssembly )
    {
        var assemblies = new List<Assembly>( capacity: 2 );

        if ( callingAssembly is not null )
        {
            assemblies.Add( callingAssembly );
        }

        if ( Assembly.GetEntryAssembly() is { } entryAssembly && entryAssembly != callingAssembly )
        {
            assemblies.Add( entryAssembly );
        }

        return [.. assemblies];
    }

    // HACK: the json configuration is internal; this approach negates the use of reflection
    // REF: https://github.com/dotnet/aspnetcore/blob/08a9fc2c3864d99759ab3d71cfda868d852bfc4b/src/OpenApi/src/Extensions/OpenApiServiceCollectionExtensions.cs#L121
    private static ServiceDescriptor? GetJsonConfiguration()
    {
        var services = new ServiceCollection();
        services.AddOpenApi( "*" );
        return services.SingleOrDefault( sd => sd.ServiceType == typeof( IConfigureOptions<JsonOptions> ) );
    }

    private static object ResolveDocumentProvider( IServiceProvider provider ) =>
        provider.GetRequiredService<KeyedServiceContainer>().GetRequiredService( Type.IDocumentProvider );

    [UnconditionalSuppressMessage( "ILLink", "IL3050" )]
    private static KeyedServiceContainer NewRequestServices( IServiceProvider services )
    {
        var provider = services.GetRequiredService<IApiVersionDescriptionProvider>();
        var container = new KeyedServiceContainer( services );
        var type = typeof( IOpenApiDocumentProvider );
        var descriptions = provider.ApiVersionDescriptions;
        var names = new List<string>( descriptions.Count );

        for ( var i = 0; i < descriptions.Count; i++ )
        {
            var description = descriptions[i];

            // REF: https://github.com/dotnet/aspnetcore/blob/319e87fd950a99f3baae2aa79db3d4fb68783d85/src/OpenApi/src/Extensions/OpenApiServiceCollectionExtensions.cs#L64
#pragma warning disable CA1308 // Normalize strings to uppercase
            var key = description.GroupName.ToLowerInvariant();
#pragma warning restore CA1308

            names.Add( key );
            container.AddService( Type.OpenApiSchemaService, key, Class.OpenApiSchemaService.New );
            container.AddService( Type.OpenApiDocumentService, key, Class.OpenApiDocumentService.New );
            container.AddService( type, key, ( sp, k ) => sp.GetRequiredKeyedService( Type.OpenApiDocumentService, k ) );
        }

        if ( names.Count > 0 )
        {
            var array = Array.CreateInstance( Type.NamedService, names.Count );

            for ( var i = 0; i < names.Count; i++ )
            {
                array.SetValue( Class.NamedService.New( names[i] ), i );
            }

            container.AddService( Type.IDocumentProvider, Class.OpenApiDocumentProvider.New );
            container.AddService( Type.IEnumerableOfNamedService, array );
        }

        return container;
    }
}