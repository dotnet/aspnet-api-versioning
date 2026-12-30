// Copyright (c) .NET Foundation and contributors. All rights reserved.

namespace Asp.Versioning.OpenApi.Transformers;

using Asp.Versioning.OpenApi.Simulators;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;

public sealed class XmlCommentsFilesTest : IDisposable
{
    private const string UserId = "T:Asp.Versioning.OpenApi.Simulators.User";
    private const string AddressId = "T:Asp.Versioning.OpenApi.Simulators.Address";
    private static readonly Assembly ThisAssembly = typeof( XmlCommentsFilesTest ).Assembly;
    private static readonly string ThisFile = ThisAssembly.GetName().Name + ".xml";
    private readonly string directory = Directory.CreateTempSubdirectory( "xml-comments-" ).FullName;

    [Fact]
    public void members_should_be_retrieved_from_multiple_files()
    {
        // arrange
        var first = AddFile( "A.xml", UserId, "<summary>A user</summary>" );
        var second = AddFile( "B.xml", AddressId, "<summary>An address</summary>" );

        // act
        var comments = XmlComments.FromFiles( first, second );

        // assert
        comments.GetSummary( typeof( User ) ).Should().Be( "A user" );
        comments.GetSummary( typeof( Address ) ).Should().Be( "An address" );
    }

    [Fact]
    public void first_file_should_have_precedence()
    {
        // arrange
        var first = AddFile( "A.xml", UserId, "<summary>First</summary>" );
        var second = AddFile( "B.xml", UserId, "<summary>Second</summary>" );

        // act
        var comments = XmlComments.FromFiles( first, second );

        // assert
        comments.GetSummary( typeof( User ) ).Should().Be( "First" );
    }

    [Fact]
    public void inheritdoc_should_resolve_from_another_file()
    {
        // arrange
        var first = AddFile( "A.xml", UserId, $"<inheritdoc cref=\"{AddressId}\" />" );
        var second = AddFile( "B.xml", AddressId, "<summary>An address</summary>" );

        // act
        var comments = XmlComments.FromFiles( first, second );

        // assert
        comments.GetSummary( typeof( User ) ).Should().Be( "An address" );
    }

    [Fact]
    public void derived_comments_should_access_each_document()
    {
        // arrange
        var first = AddFile( "A.xml", UserId, "<summary>A <see langword=\"null\" /> user</summary>" );
        var missing = Path.Combine( directory, "Missing.xml" );
        var second = AddFile( "B.xml", AddressId, "<summary>An address</summary>" );

        // act
        var comments = new DerivedXmlComments( first, missing, second );

        // assert
        comments.AssemblyNames.Should().Equal( "A", "B" );
        comments.GetSummary( typeof( User ) ).Should().Be( "A <see langword=\"null\" /> user" );
    }

    [Fact]
    public void resolve_should_discover_files_in_order_of_precedence()
    {
        // arrange
        var explicitDirectory = Directory.CreateDirectory( Path.Combine( directory, "explicit" ) ).FullName;
        var custom = Path.Combine( explicitDirectory, "Models.xml" );
        var options = new XmlCommentsOptions() { Files = { custom } };
        var library = AddFile( "Library.xml", UserId, string.Empty );

        AddFile( "Models.xml", UserId, string.Empty );
        AddFile( ThisFile, UserId, string.Empty );
        File.WriteAllText( Path.Combine( directory, "settings.xml" ), "<settings />" );
        File.WriteAllText( Path.Combine( directory, "docbook.xml" ), "<doc><title /></doc>" );
        File.WriteAllText( Path.Combine( directory, "malformed.xml" ), "<doc" );

        // act
        var files = XmlCommentsFileResolver.Resolve( options, [ThisAssembly], directory, directory );

        // assert
        files[0].Should().Be( custom );
        Path.GetFileName( files[1] ).Should().Be( ThisFile );
        files.Should().Contain( library );
        files.Select( Path.GetFileName ).Should().OnlyHaveUniqueItems()
             .And.NotContain( ["settings.xml", "docbook.xml", "malformed.xml"] );
    }

    [Fact]
    public void resolve_should_only_use_explicit_files_when_discovery_is_disabled()
    {
        // arrange
        var options = new XmlCommentsOptions() { DiscoverFiles = false, Files = { "Models.xml" } };

        AddFile( "Library.xml", UserId, string.Empty );

        // act
        var files = XmlCommentsFileResolver.Resolve( options, [ThisAssembly], directory, directory );

        // assert
        files.Should().Equal( "Models.xml" );
    }

    [Fact]
    public void add_open_api_should_use_configured_files()
    {
        // arrange
        var file = AddFile( "Models.xml", UserId, "<summary>Configured</summary>" );
        var builder = WebApplication.CreateBuilder();

        builder.Services.AddApiVersioning().AddOpenApi();
        builder.Services.Configure<XmlCommentsOptions>( options => options.Files.Add( file ) );

        using var services = builder.Services.BuildServiceProvider();

        // act
        var transformer = services.GetRequiredService<XmlCommentsTransformer>();

        // assert
        var documentation = (XmlComments) typeof( XmlCommentsTransformer )
            .GetProperty( "Documentation", BindingFlags.Instance | BindingFlags.NonPublic )
            .GetValue( transformer );

        documentation.GetSummary( typeof( User ) ).Should().Be( "Configured" );
        documentation.GetSummary( typeof( MinimalApi ).GetMethod( nameof( MinimalApi.Get ) ) ).Should().Be( "Test" );
        documentation.GetSummary( typeof( VersionedOpenApiOptions ) ).Should().NotBeEmpty();
        services.GetRequiredService<XmlCommentsTransformer>().Should().BeSameAs( transformer );
    }

    [Fact]
    public async Task transformer_should_use_custom_comments()
    {
        // arrange
        var file = AddFile( "A.xml", UserId, "<summary>A <see langword=\"null\" /> user</summary>" );
        var transformer = new XmlCommentsTransformer( new DerivedXmlComments( file ) );
        var schema = new OpenApiSchema();
        var context = new OpenApiSchemaTransformerContext()
        {
            DocumentName = "v1",
            JsonTypeInfo = JsonSerializerOptions.Default.GetTypeInfo<User>(),
            JsonPropertyInfo = default,
            ParameterDescription = default,
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
        };

        // act
        await transformer.TransformAsync( schema, context, TestContext.Current.CancellationToken );

        // assert
        schema.Description.Should().Be( "A <see langword=\"null\" /> user" );
    }

    public void Dispose() => Directory.Delete( directory, recursive: true );

    private string AddFile( string fileName, string id, string content )
    {
        var path = Path.Combine( directory, fileName );
        var name = Path.GetFileNameWithoutExtension( fileName );

        File.WriteAllText(
            path,
            $"<doc><assembly><name>{name}</name></assembly><members><member name=\"{id}\">{content}</member></members></doc>" );

        return path;
    }

    private sealed class DerivedXmlComments( params string[] paths ) : XmlComments( paths )
    {
        public IEnumerable<string> AssemblyNames => Xml.Select( document => document.Root.Element( "assembly" ).Value );

        public override string GetSummary( MemberInfo member ) =>
            string.Concat(
                Xml.Descendants( "member" )
                   .First( element => element.Attribute( "name" ).Value == "T:" + ( (Type) member ).FullName )
                   .Element( "summary" )
                   .Nodes()
                   .Select( node => node.ToString() ) );
    }
}