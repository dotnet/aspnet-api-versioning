// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.ApiExplorer;

using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using System.Collections;
using System.Diagnostics.CodeAnalysis;

internal static class ModelMetadataElementExtensions
{
    private const string EnhancedModelMetadataSwitch =
        "Microsoft.AspNetCore.Mvc.ApiExplorer." + nameof( IsEnhancedModelMetadataSupported );

    // REF: https://github.com/dotnet/aspnetcore/blob/main/src/Mvc/Mvc.Abstractions/src/ModelBinding/ModelMetadata.cs
    private static readonly bool IsEnhancedModelMetadataSupported =
        !AppContext.TryGetSwitch( EnhancedModelMetadataSwitch, out var enabled ) || enabled;

    extension( ModelMetadata metadata )
    {
        // PublishAot disables enhanced model metadata, even when the application isn't natively compiled. the element
        // type is not resolved and ModelMetadata.ElementType, which backs ElementMetadata, throws an exception. the
        // remaining metadata, such as the model type and its properties, is still available
        internal ModelMetadata? GetElementMetadata( IModelMetadataProvider provider )
        {
            if ( IsEnhancedModelMetadataSupported || metadata is not DefaultModelMetadata )
            {
                return metadata.ElementMetadata;
            }

            return GetElementType( metadata.ModelType ) is { } elementType
                ? provider.GetMetadataForType( elementType )
                : default;
        }

        // a type with no members of its own has nothing to filter
        internal bool HasNoMembers( IModelMetadataProvider provider ) =>
            metadata.Properties.Count == 0 && metadata.GetElementMetadata( provider ) is null;
    }

    [UnconditionalSuppressMessage(
        "ILLink",
        "IL2070",
        Justification = "The interfaces of a collection are preserved by the JSON serialization metadata required to use it" )]
    private static Type? GetElementType( Type type )
    {
        if ( type.IsArray )
        {
            return type.GetElementType();
        }

        if ( type == typeof( string ) || !typeof( IEnumerable ).IsAssignableFrom( type ) )
        {
            return default;
        }

        var enumerable = IsGenericEnumerable( type ) ? type : Array.Find( type.GetInterfaces(), IsGenericEnumerable );

        return enumerable?.GenericTypeArguments[0] ?? typeof( object );
    }

    private static bool IsGenericEnumerable( Type type ) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof( IEnumerable<> );
}