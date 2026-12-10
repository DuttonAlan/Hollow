using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services.Exceptions;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Controllers.Filters;

/// <summary>
/// Limits an upload's request to <see cref="AttachmentOptions.MaxFileBytes"/>. MVC's own attributes only take
/// constants. Reads the form here, as model binding would answer 400 instead of 413 to a request that is too large.
/// </summary>
public sealed class UploadSizeLimitFilter(IOptions<AttachmentOptions> options) : IAsyncResourceFilter
{
    /// <summary>
    /// Room for the multipart headers around the file.
    /// </summary>
    private const long MultipartOverheadBytes = 64 * 1024;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var http = context.HttpContext;
        var maxRequestBytes = options.Value.MaxFileBytes + MultipartOverheadBytes;

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } bodySize)
        {
            bodySize.MaxRequestBodySize = maxRequestBytes;
        }

        http.Features.Set<IFormFeature>(
            new FormFeature(http.Request, new FormOptions { MultipartBodyLengthLimit = maxRequestBytes }));

        if (http.Request.HasFormContentType)
        {
            try
            {
                await http.Request.ReadFormAsync(http.RequestAborted);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                // Exception filters don't see what resource filters throw, so the answer is written here.
                var tooLarge = ex is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge };
                var problem = tooLarge
                    ? TypedResults.Problem(new FileTooLargeException().Message, statusCode: StatusCodes.Status413PayloadTooLarge)
                    : TypedResults.Problem("The upload could not be read.", statusCode: StatusCodes.Status400BadRequest);
                await problem.ExecuteAsync(http);
                context.Result = new EmptyResult();
                return;
            }
        }

        await next();
    }
}
