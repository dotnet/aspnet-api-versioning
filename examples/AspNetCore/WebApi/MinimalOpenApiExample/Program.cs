using ApiVersioning.Examples.Services;
using Asp.Versioning;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using System.Reflection;

[assembly: AssemblyDescription( "An example API" )]

var builder = WebApplication.CreateBuilder( args );
var services = builder.Services;

services.AddProblemDetails();
services.AddApiVersioning(
            options =>
            {
                // reporting api versions will return the headers
                // "api-supported-versions" and "api-deprecated-versions"
                options.ReportApiVersions = true;

                options.Policies.Deprecate( 0.9 )
                                .Effective( DateTimeOffset.Now )
                                .Link( "policy.html" )
                                    .Title( "Version Deprecation Policy" )
                                    .Type( "text/html" );

                options.Policies.Sunset( 0.9 )
                                .Effective( DateTimeOffset.Now.AddDays( 60 ) )
                                .Link( "policy.html" )
                                    .Title( "Version Sunset Policy" )
                                    .Type( "text/html" );
            } )
        .AddApiExplorer(
            options =>
            {
                // add the versioned api explorer, which also adds IApiVersionDescriptionProvider service
                // note: the specified format code will format the version as "'v'major[.minor][-status]"
                options.GroupNameFormat = "'v'VVV";

                // note: this option is only necessary when versioning by url segment. the SubstitutionFormat
                // can also be used to control the format of the API version in route templates
                options.SubstituteApiVersionInUrl = true;
            } )
        .AddOpenApi( options => options.Document.AddScalarTransformers() );

// a controller describes its tag with xml comments, but a minimal api does not have an equivalent. WithDescription
// describes each operation rather than the tag, so the descriptions are provided by a document transformer.
// note: ConfigureAll runs the transformer before api versioning adds any policies for the api to the description
services.ConfigureAll<OpenApiOptions>(
    options => options.AddDocumentTransformer(
        ( document, context, cancellationToken ) =>
        {
            foreach ( var tag in document.Tags ?? Enumerable.Empty<OpenApiTag>() )
            {
                tag.Description = tag.Name switch
                {
                    "Orders" => "Place, update, and review orders.",
                    "People" => "Find and add people.",
                    _ => tag.Description,
                };
            }

            return Task.CompletedTask;
        } ) );

var app = builder.Build();

app.MapOrders().ToV1().ToV2().ToV3();
app.MapPeople().ToV1().ToV2().ToV3();

if ( app.Environment.IsDevelopment() )
{
    app.MapOpenApi().WithDocumentPerVersion();
    app.MapScalarApiReference(
        options =>
        {
            var descriptions = app.DescribeApiVersions();

            for ( var i = 0; i < descriptions.Count; i++ )
            {
                var description = descriptions[i];
                var isDefault = i == descriptions.Count - 1;

                options.AddDocument( description.GroupName, description.GroupName, isDefault: isDefault );
            }
        } );
}

app.Run();