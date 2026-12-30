// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi;

using System.Text.Json.Serialization;

[JsonSerializable( typeof( Catalog ) )]
[JsonSerializable( typeof( List<Catalog> ) )]
[JsonSerializable( typeof( Catalog[] ) )]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;