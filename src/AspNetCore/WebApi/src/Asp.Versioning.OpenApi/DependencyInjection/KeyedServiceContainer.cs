// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable IDE0130

namespace Microsoft.Extensions.DependencyInjection;

using System.ComponentModel.Design;

internal sealed class KeyedServiceContainer( IServiceProvider parent ) :
    ServiceContainer( parent ),
    IKeyedServiceProvider,
    IServiceScopeFactory
{
    private readonly IServiceProvider parent = parent;
    private readonly Dictionary<object, ServiceContainer> keyedServices = [];
    private bool disposed;

    // without this, scopes are created by the parent, which does not know about the services in this container
    public override object? GetService( Type serviceType ) =>
        serviceType == typeof( IServiceScopeFactory ) ? this : base.GetService( serviceType );

    IServiceScope IServiceScopeFactory.CreateScope() => new KeyedServiceScope( parent.CreateAsyncScope() );

    private object? GetKeyedService( Type serviceType, object? serviceKey )
    {
        if ( serviceKey is not null && keyedServices.TryGetValue( serviceKey, out var container ) )
        {
            if ( container.GetService( serviceType ) is { } service )
            {
                return service;
            }
        }

        return default;
    }

    object? IKeyedServiceProvider.GetKeyedService( Type serviceType, object? serviceKey ) =>
        GetKeyedService( serviceType, serviceKey ) ?? parent.GetKeyedService( serviceType, serviceKey );

    object IKeyedServiceProvider.GetRequiredKeyedService( Type serviceType, object? serviceKey ) =>
        GetKeyedService( serviceType, serviceKey ) ?? parent.GetRequiredKeyedService( serviceType, serviceKey );

    public void AddService( Type serviceType, Func<IServiceProvider, object> activator ) =>
        AddService( serviceType, ( sp, _ ) => activator( sp ) );

    public void AddService( Type serviceType, string serviceKey, Func<IServiceProvider, string, object> activator )
    {
        if ( !keyedServices.TryGetValue( serviceKey, out var container ) )
        {
            keyedServices.Add( serviceKey, container = new() );
        }

        container.AddService( serviceType, ( _, _ ) => activator( this, serviceKey ) );
    }

    protected override void Dispose( bool disposing )
    {
        base.Dispose( disposing );

        if ( disposed )
        {
            return;
        }

        disposed = true;

        foreach ( var container in keyedServices.Values )
        {
            container.Dispose();
        }
    }

    private sealed class KeyedServiceScope( AsyncServiceScope scope ) : IServiceScope, IAsyncDisposable
    {
        // the container is transient and is disposed with the scope that it is resolved from
        public IServiceProvider ServiceProvider { get; } = scope.ServiceProvider.GetRequiredService<KeyedServiceContainer>();

        public void Dispose() => scope.Dispose();

        public ValueTask DisposeAsync() => scope.DisposeAsync();
    }
}