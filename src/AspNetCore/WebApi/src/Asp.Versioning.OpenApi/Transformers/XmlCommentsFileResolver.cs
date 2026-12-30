// Copyright (c) .NET Foundation and contributors. All rights reserved.

#nullable enable

namespace Asp.Versioning.OpenApi.Transformers;

using System.Reflection;
using System.Xml;

internal static class XmlCommentsFileResolver
{
    public static IReadOnlyList<string> Resolve(
        XmlCommentsOptions options,
        IReadOnlyList<Assembly> assemblies,
        string contentRootPath ) =>
        Resolve( options, assemblies, contentRootPath, AppContext.BaseDirectory );

    // files are returned in order of precedence: explicitly configured, the specified assemblies, and then everything else
    // in the output. the referenced assemblies are not used to find files because they are unavailable in native AOT
    internal static IReadOnlyList<string> Resolve(
        XmlCommentsOptions options,
        IReadOnlyList<Assembly> assemblies,
        string contentRootPath,
        string baseDirectory )
    {
        var files = new List<string>( options.Files );

        if ( !options.DiscoverFiles )
        {
            return files;
        }

        // the same file can be found in more than one directory, but it should only be loaded once
        var names = new HashSet<string>( files.Select( file => Path.GetFileName( file ) ), StringComparer.OrdinalIgnoreCase );
        var directories = new List<string>( capacity: assemblies.Count + 1 );

        for ( var i = 0; i < assemblies.Count; i++ )
        {
            var name = assemblies[i].GetName().Name + ".xml";
            var directory = GetDirectory( assemblies[i] );

            if ( !string.IsNullOrEmpty( directory ) )
            {
                directories.Add( directory );
            }

            string?[] candidates = [directory, contentRootPath, baseDirectory];

            for ( var j = 0; j < candidates.Length; j++ )
            {
                if ( string.IsNullOrEmpty( candidates[j] ) )
                {
                    continue;
                }

                var path = Path.Join( candidates[j], name );

                if ( File.Exists( path ) )
                {
                    if ( names.Add( name ) )
                    {
                        files.Add( path );
                    }

                    break;
                }
            }
        }

        // the base directory belongs to the tool when documents are generated at build time, so the location of the
        // assemblies has to be considered as well. the content root is not because it can contain any type of file
        directories.Add( baseDirectory );

        foreach ( var directory in directories.Distinct( StringComparer.Ordinal ) )
        {
            if ( !Directory.Exists( directory ) )
            {
                continue;
            }

            foreach ( var path in Directory.EnumerateFiles( directory, "*.xml" ).Order( StringComparer.Ordinal ) )
            {
                var name = Path.GetFileName( path );

                if ( !names.Contains( name ) && IsXmlComments( path ) )
                {
                    names.Add( name );
                    files.Add( path );
                }
            }
        }

        return files;
    }

    [UnconditionalSuppressMessage( "ILLink", "IL3000" )]
    private static string? GetDirectory( Assembly assembly )
    {
        try
        {
            return Path.GetDirectoryName( assembly.Location );
        }
        catch ( NotSupportedException )
        {
            return default;
        }
    }

    // an application can have other xml files in its output. only the beginning of the file is read to tell them apart
    private static bool IsXmlComments( string path )
    {
        try
        {
            using var reader = XmlReader.Create( path );

            return reader.MoveToContent() == XmlNodeType.Element
                   && reader.LocalName == "doc"
                   && reader.ReadToDescendant( "assembly" )
                   && reader.Depth == 1;
        }
        catch ( Exception ex ) when ( ex is XmlException or IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }
}