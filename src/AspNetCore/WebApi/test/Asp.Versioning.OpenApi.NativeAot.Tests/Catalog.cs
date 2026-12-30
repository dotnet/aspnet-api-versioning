// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable CA1002 // Do not expose generic lists
#pragma warning disable CA1819 // Properties should not return arrays
#pragma warning disable CA2227 // Collection properties should be read only
#pragma warning disable SA1402 // File may only contain a single type

namespace Asp.Versioning.OpenApi;

/// <summary>
/// Represents a catalog.
/// </summary>
public class Catalog
{
    /// <summary>
    /// Gets or sets the catalog identifier.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the publisher.
    /// </summary>
    public Publisher Publisher { get; set; } = new();

    /// <summary>
    /// Gets or sets the catalog items.
    /// </summary>
    public List<Item> Items { get; set; } = [];

    /// <summary>
    /// Gets or sets the catalog tags.
    /// </summary>
    public Tag[] Tags { get; set; } = [];

    /// <summary>
    /// Gets or sets the catalog notes.
    /// </summary>
    [VisibleInApiVersion( "2.0" )]
    public string Notes { get; set; } = string.Empty;
}

/// <summary>
/// Represents a publisher.
/// </summary>
public class Publisher
{
    /// <summary>
    /// Gets or sets the publisher name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the publisher country.
    /// </summary>
    [VisibleInApiVersion( "2.0" )]
    public string Country { get; set; } = string.Empty;
}

/// <summary>
/// Represents a catalog item.
/// </summary>
public class Item
{
    /// <summary>
    /// Gets or sets the item number.
    /// </summary>
    public int Number { get; set; }

    /// <summary>
    /// Gets or sets the item discount.
    /// </summary>
    [VisibleInApiVersion( "2.0" )]
    public decimal? Discount { get; set; }
}

/// <summary>
/// Represents a catalog tag.
/// </summary>
public class Tag
{
    /// <summary>
    /// Gets or sets the tag text.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the tag rank.
    /// </summary>
    [VisibleInApiVersion( "2.0" )]
    public int Rank { get; set; }
}