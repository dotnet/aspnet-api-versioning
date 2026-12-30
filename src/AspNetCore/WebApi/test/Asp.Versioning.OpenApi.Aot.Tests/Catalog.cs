// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable CA1002 // Do not expose generic lists
#pragma warning disable CA1819 // Properties should not return arrays
#pragma warning disable CA2227 // Collection properties should be read only
#pragma warning disable SA1402 // File may only contain a single type

namespace Asp.Versioning.OpenApi;

public class Catalog
{
    public int Id { get; set; }

    public Publisher Publisher { get; set; } = new();

    public List<Item> Items { get; set; } = [];

    public Tag[] Tags { get; set; } = [];

    [VisibleInApiVersion( "2.0" )]
    public string Notes { get; set; } = string.Empty;
}

public class Publisher
{
    public string Name { get; set; } = string.Empty;

    [VisibleInApiVersion( "2.0" )]
    public string Country { get; set; } = string.Empty;
}

public class Item
{
    public int Number { get; set; }

    [VisibleInApiVersion( "2.0" )]
    public decimal? Discount { get; set; }
}

public class Tag
{
    public string Text { get; set; } = string.Empty;

    [VisibleInApiVersion( "2.0" )]
    public int Rank { get; set; }
}