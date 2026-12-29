// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.Conventions;

using Asp.Versioning;
using Asp.Versioning.OData;
#if NETFRAMEWORK
using Microsoft.AspNet.OData.Builder;
#else
using Microsoft.OData.ModelBuilder;
using System.Buffers;
#endif

/// <summary>
/// Represents an OData model bound settings <see cref="IModelConfiguration">model configuration</see>
/// that is also an <see cref="IODataQueryOptionsConvention">OData query options convention</see>.
/// </summary>
public sealed partial class ImplicitModelBoundSettingsConvention : IModelConfiguration, IODataQueryOptionsConvention
{
    // the same instance is shared by every exploration of an application, which can happen concurrently
#if NETFRAMEWORK
    private readonly object syncRoot = new();
#else
    private readonly Lock syncRoot = new();
#endif
    private readonly HashSet<Type> types = [];

    /// <inheritdoc />
    public void Apply( ODataModelBuilder builder, ApiVersion apiVersion, string? routePrefix )
    {
        ArgumentNullException.ThrowIfNull( builder );

        Type[] implicitTypes;

        lock ( syncRoot )
        {
            if ( types.Count == 0 )
            {
                return;
            }

            if ( GetExistingTypes( builder ) is HashSet<Type> existingTypes )
            {
                types.ExceptWith( existingTypes );
            }

            if ( types.Count == 0 )
            {
                return;
            }

            // the registration can be deferred until after the lock is released. use a snapshot so that it
            // does not observe the types that are added or removed by another thread in the meantime
            implicitTypes = [.. types];
        }

        // model configurations are applied unordered, which could matter.
        // defer implicit registrations in the model until all other model
        // configurations have been applied, if possible
        if ( builder is ODataConventionModelBuilder modelBuilder )
        {
            modelBuilder.OnModelCreating += builder => AddComplexTypes( builder, implicitTypes );
        }
        else
        {
            AddComplexTypes( builder, implicitTypes );
        }
    }

    private void AddType( Type type )
    {
        lock ( syncRoot )
        {
            types.Add( type );
        }
    }

    private static HashSet<Type>? GetExistingTypes( ODataModelBuilder builder )
    {
        HashSet<Type> types;

        if ( builder.StructuralTypes is ICollection<StructuralTypeConfiguration> collection )
        {
            var count = collection.Count;

            if ( count == 0 )
            {
                return default;
            }

#if NETFRAMEWORK
            var array = new StructuralTypeConfiguration[count];
            types = [];
#else
            var pool = ArrayPool<StructuralTypeConfiguration>.Shared;
            var array = pool.Rent( count );

            types = new( capacity: count );
#endif

            collection.CopyTo( array, 0 );

            for ( var i = 0; i < count; i++ )
            {
                types.Add( array[i].ClrType );
            }

#if !NETFRAMEWORK
            pool.Return( array, clearArray: true );
#endif

            return types;
        }

        using var structuralTypes = builder.StructuralTypes.GetEnumerator();

        if ( !structuralTypes.MoveNext() )
        {
            return default;
        }

        types = [structuralTypes.Current.ClrType];

        while ( structuralTypes.MoveNext() )
        {
            types.Add( structuralTypes.Current.ClrType );
        }

        return types;
    }

    private static void AddComplexTypes( ODataModelBuilder builder, Type[] types )
    {
        for ( var i = 0; i < types.Length; i++ )
        {
            builder.AddComplexType( types[i] );
        }
    }
}