// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable IDE0130

namespace Microsoft.AspNetCore.Mvc.ApiExplorer;

using Microsoft.AspNetCore.OData.Routing;

internal static class ApiDescriptionExtensions
{
    extension( ApiDescription description )
    {
        internal bool IsODataLike
        {
            get
            {
                var parameters = description.ActionDescriptor.Parameters;

                for ( var i = 0; i < parameters.Count; i++ )
                {
                    if ( parameters[i].ParameterType.IsODataQueryOptions )
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        // ad hoc metadata only exists to explore an api. it is associated with the description, which is unique to each
        // exploration, because adding it to the action, which is shared, would make routing treat it as an odata endpoint
        internal IODataRoutingMetadata[] ODataRoutingMetadata
        {
            get => description.GetProperty<IODataRoutingMetadata[]>() ??
                   description.ActionDescriptor.EndpointMetadata?.OfType<IODataRoutingMetadata>().ToArray() ??
                   [];
            set => description.SetProperty( value );
        }
    }
}