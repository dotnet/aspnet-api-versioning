// Copyright (c) .NET Foundation and contributors. All rights reserved.

#pragma warning disable SA1629

namespace Asp.Versioning.OpenApi.Simulators;

/// <summary>
/// Represents a model with examples.
/// </summary>
public class Exemplified
{
    /// <summary>
    /// Gets or sets plain text.
    /// </summary>
    /// <example>John Doe</example>
    public string Text { get; set; }

    /// <summary>
    /// Gets or sets text that happens to be a valid number.
    /// </summary>
    /// <example>98052</example>
    public string PostalCode { get; set; }

    /// <summary>
    /// Gets or sets text containing quotes.
    /// </summary>
    /// <example>say "hi"</example>
    public string Quoted { get; set; }

    /// <summary>
    /// Gets or sets text containing backslashes.
    /// </summary>
    /// <example>C:\temp</example>
    public string Path { get; set; }

    /// <summary>
    /// Gets or sets a number.
    /// </summary>
    /// <example>42</example>
    public int Number { get; set; }

    /// <summary>
    /// Gets or sets a value without an example.
    /// </summary>
    public string None { get; set; }

    /// <summary>
    /// Gets or sets a user, which has a schema of its own.
    /// </summary>
    /// <example>{"userName":"Jane Doe","email":"jane.doe@example.com"}</example>
    public User User { get; set; }
}