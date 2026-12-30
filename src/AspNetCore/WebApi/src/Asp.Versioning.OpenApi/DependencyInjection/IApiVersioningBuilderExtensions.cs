// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable IDE0130

namespace Microsoft.Extensions.DependencyInjection;

using Asp.Versioning;
using Asp.Versioning.OpenApi;
using Asp.Versioning.OpenApi.Configuration;
using Asp.Versioning.OpenApi.Transformers;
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
    // native AOT resolves the calling assembly from the stack trace, which an application can disable by setting
    // StackTraceSupport to false. StackTrace.IsSupported is internal, but it is backed by a switch that can be tested. the
    // switch does not apply when dynamic code is supported
    // REF: https://github.com/dotnet/runtime/blob/main/src/coreclr/nativeaot/System.Private.CoreLib/src/System/Reflection/Assembly.NativeAot.cs
    private static readonly bool IsCallingAssemblySupported =
        RuntimeFeature.IsDynamicCodeSupported
        || !AppContext.TryGetSwitch( "System.Diagnostics.StackTrace.IsSupported", out var supported )
        || supported;

    extension( IApiVersioningBuilder builder )
    {
        /// <summary>
        /// Adds OpenAPI support for API versioning.
        /// </summary>
        /// <returns>The original <see cref="IApiVersioningBuilder">builder</see>.</returns>
        public IApiVersioningBuilder AddOpenApi()
        {
            ArgumentNullException.ThrowIfNull( builder );

            AddOpenApiServices( builder, GetAssemblies( IsCallingAssemblySupported ? Assembly.GetCallingAssembly() : default ) );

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

            AddOpenApiServices( builder, GetAssemblies( IsCallingAssemblySupported ? Assembly.GetCallingAssembly() : default ) );
            builder.Services.Configure( configureOptions );

            return builder;
        }
    }

    [UnconditionalSuppressMessage( "ILLink", "IL2026" )]
    private static void AddOpenApiServices( IApiVersioningBuilder builder, Assembly[] assemblies )
    {
        builder.AddApiExplorer();

        var services = builder.Services;

        services.AddSingleton<IAdditionalOpenApiDocumentNameResolver, OpenApiVersionedDocumentNamesResolver>();
        services.AddSingleton<VersionedOpenApiOptionsFactory>();
        services.AddOpenApiCore();
        services.TryAddEnumerable( Transient<IPostConfigureOptions<OpenApiOptions>, ConfigureOpenApiOptions>() );
        services.TryAdd( Singleton<IOptionsFactory<VersionedOpenApiOptions>>( EM.GetRequiredService<VersionedOpenApiOptionsFactory> ) );
        services.TryAddSingleton( sp => NewXmlCommentsTransformer( sp, assemblies ) );
        services.TryAddTransient<GrpcWellKnownTypeSchemaTransformer>();
    }

    private static XmlCommentsTransformer NewXmlCommentsTransformer( IServiceProvider serviceProvider, Assembly[] assemblies )
    {
        var options = serviceProvider.GetRequiredService<IOptions<XmlCommentsOptions>>().Value;
        var environment = serviceProvider.GetRequiredService<IHostEnvironment>();

        return new( XmlCommentsFileResolver.Resolve( options, assemblies, environment.ContentRootPath ) );
    }

    // NOTE: The calling assembly must be captured at the call site that invokes AddOpenApi. It is usually the entry point
    // to the application, but it can also be an extension library. The entry assembly has precedence because it is the
    // application, except when documents are generated at build time. The entry assembly is then the tool, which has no XML
    // comments, and the calling assembly is what locates the output of the application.
    //
    // the calling assembly can be null when it is not supported or cannot be resolved, so only the entry assembly is used
    private static Assembly[] GetAssemblies( Assembly? callingAssembly )
    {
        var assemblies = new List<Assembly>( capacity: 2 );

        if ( Assembly.GetEntryAssembly() is { } entryAssembly )
        {
            assemblies.Add( entryAssembly );
        }

        if ( callingAssembly is not null && !assemblies.Contains( callingAssembly ) )
        {
            assemblies.Add( callingAssembly );
        }

        return [.. assemblies];
    }
}