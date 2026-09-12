using System.Text.Json;
using DataPdAI.Gateway.Exceptions;
using DataPdAI.Gateway.Models.OpenAI;


namespace DataPdAI.Gateway.Middleware;


public sealed class ExceptionHandlingMiddleware
{

    private readonly RequestDelegate _next;

    private readonly ILogger<ExceptionHandlingMiddleware> _logger;



    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }





    public async Task InvokeAsync(
        HttpContext context)
    {

        try
        {
            await _next(context);
        }



        catch (GatewayException ex)
        {

            _logger.LogWarning(
                ex,
                "Gateway exception occurred");



            await WriteErrorAsync(
                context,
                ex.StatusCode,
                ex.Message,
                ex.ErrorType,
                ex.ErrorCode);

        }




        catch (OperationCanceledException ex)
        {

            _logger.LogWarning(
                ex,
                "Request timeout");


            await WriteErrorAsync(
                context,
                StatusCodes.Status504GatewayTimeout,
                "Request timeout.",
                "timeout_error",
                "gateway_timeout");

        }





        catch (Exception ex)
        {

            _logger.LogError(
                ex,
                "Unhandled gateway exception");



            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "Internal server error.",
                "server_error",
                "internal_server_error");

        }

    }







    private static async Task WriteErrorAsync(
        HttpContext context,
        int statusCode,
        string message,
        string type,
        string code)
    {


        if (context.Response.HasStarted)
            return;



        context.Response.Clear();



        context.Response.StatusCode =
            statusCode;



        context.Response.ContentType =
            "application/json";




        var response =
            new OpenAIErrorResponse
            {
                Error =
                {
                    Message = message,

                    Type = type,

                    Code = code,

                    Param = null,

                    TraceId =
                        context.TraceIdentifier
                }
            };





        await context.Response.WriteAsync(

            JsonSerializer.Serialize(
                response,
                new JsonSerializerOptions
                {
                    PropertyNamingPolicy =
                        JsonNamingPolicy.CamelCase
                })

        );

    }


}
