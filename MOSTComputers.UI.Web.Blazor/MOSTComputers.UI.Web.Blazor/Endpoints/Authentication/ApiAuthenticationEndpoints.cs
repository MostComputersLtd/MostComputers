using System.Buffers.Text;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using MOSTComputers.Services.Authentication.Contracts;
using MOSTComputers.Services.Identity.DAL.Contracts;
using MOSTComputers.Services.Identity.Models;
using MOSTComputers.Services.Identity.Models.Customers;
using MOSTComputers.UI.Web.Blazor.Utils;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.Server.AspNetCore;
using Scalar.AspNetCore;
using static MOSTComputers.UI.Web.Blazor.Utils.OpenApiUtils;
using static MOSTComputers.UI.Web.Blazor.Endpoints.EndpointErrorHandlingCommonElements;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace MOSTComputers.UI.Web.Blazor.Endpoints.Authentication;

public static class ApiAuthenticationEndpoints
{
    internal sealed class ApiClientRequest
    {
        [Required]
        public string? name { get; init; }

        [Required]
        public string[] scopes { get; init; } = [];
    }

    internal sealed record ApiClientResponse(

        [property: Description("The client identifier.")]
        string client_id,

        [property: Description("The client secret.")]
        string client_secret);

    internal sealed record TokenRequest(

        [property: Description("The OAuth 2.0 grant type. Must be 'client_credentials'.")]
        string grant_type,

        [property: Description("The client identifier.")]
        string client_id,

        [property: Description("The client secret.")]
        string client_secret,

        [property: Description("The space-separated scopes requested for the access token.")]
        string scope);

    internal sealed record TokenSuccessResponse(
        [property: Description("The OAuth 2.0 Access Token.")]
        string access_token,

        [property: Description("The OAuth 2.0 Token Type, usually 'Bearer'")]
        string token_type,

        [property: Description("The time from now in seconds, during which the token expires")]
        int expires_in
    );

    internal const string EndpointGroupRoute = EndpointRoutingCommonElements.ApiEndpointPathPrefix + "auth/";

    private static readonly string[] _defaultApplicationPermissions = new[]
    {
        Permissions.Endpoints.Token,
        Permissions.GrantTypes.ClientCredentials,

        //Permissions.Prefixes.Scope + AuthenticationUtils.Scopes.ReadInvoices,
        //Permissions.Prefixes.Scope + AuthenticationUtils.Scopes.ReadWarrantyCards,
        //Permissions.Prefixes.Scope + AuthenticationUtils.Scopes.ReadOrders,
    };

    private const string _authorizationHeaderName = "Authorization";
    private const string _basicTokenPrefix = "Basic ";
    private const char _usernameAndPasswordSplitCharacter = ':';

    private const string _registerCodeSample = 
        """
        async function applyForRemoteAccessClient() {

            // To Request an API client_id and client_secret you need to use HTTP Basic Authentication,
            // by concatenating your current username and password with a single ':' and no space in between,
            // then encode the whole string using base64 and send a POST Request to 'https://portal.mostbg.com/api/auth/register/secret',
            // including the base64 data in your Authorization header.
            // If successful you should recieve a 201 Created response with json data in the form of:
            // {
            //     client_id: "<YOUR_CLIENT_ID>"
            //     client_secret: "<YOUR_CLIENT_SECRET>"
            // }
            //
            // NOTE: You must use HTTPS, HTTP-only Requests are denied
            // WARNING: You can only have 1 client per-user, if you try again after obtaining one, you will get a 409 Confict result

            const username = "<YOUR_USERNAME>";
            const password = "<YOUR_PASSWORD>";

            const authenticationData = btoa(`${username}:${password}`);

            const url = "https://portal.mostbg.com/api/auth/register/secret";

            const response = await fetch(url, {
                method: "POST",
                headers: {
                    'Accept': 'application/json',
                    'Authorization': `Basic ${authenticationData}`
                }
            });

            if (response.status === 401) {

                console.log("This only happens with bad credentials");

                return;
            }

            if (response.status !== 201) {

                console.log(response.statusText);

                return;
            }

            const secretJson = await response.json();

            const client_id = secretJson.client_id;
            const client_secret = secretJson.client_secret;

            console.log(client_id);
            console.log(client_secret);
        }
        """;

    private const string _exchangeCodeSample = 
        """
        async function applyForAnAccessToken() {

            // To Request a token you need to use OAuth 2.0 Client Credentials Flow Authentication,
            // by including the client_id and client_secret (no-encoding needed) in the Authorization header.
            // You need to send a POST request to 'https://portal.mostbg.com/api/auth/token'
            // If successful you should recieve a 201 Created response with json data in the form of:
            // {
            //     "access_token": "<YOUR_TOKEN>",
            //     "token_type": "Bearer",
            //     "expires_in": "<SECONDS_UNTIL_EXPIRATION>"
            // }
            //
            // NOTE: you must use HTTPS, HTTP-only Requests are denied

            // Scopes specify what operations you are requesting to do with this token:
            const scopes = "invoices.read warrantyCards.read orders.read";

            const url = "https://portal.mostbg.com/api/auth/connect/token";
            
            const response = fetch(url, {
                method: "POST",
                headers: {
                    "Content-Type": "application/x-www-form-urlencoded"
                },
                body: new URLSearchParams({
                    grant_type: "client_credentials",
                    client_id: "<YOUR_CLIENT_ID>",
                    client_secret: "<YOUR_CLIENT_SECRET>",
                    scope: scopes
                })
            });

            if (response.status === 401) {

                console.log("This only happens with malformed request or invalid client_id and client_secret");

                return;
            }

            if (response.status !== 201) {

                console.log(response.statusText);

                return;
            }

            const tokenJson = await response.json();

            const access_token = tokenJson.access_token;
            const token_type = tokenJson.token_type;
            const expires_in = tokenJson.expires_in;

            console.log(access_token);
            console.log(token_type);
            console.log(expires_in);
        }

        // Token usage example:
        async function readInvoice() {

            const invoiceNumber = "<YOUR_INVOICE_NUMBER>"

            const url = `https://portal.mostbg.com/api/documents/invoice/xml/number=${invoiceNumber}`;

            const response = await fetch(url, {
                method: "POST",
                headers: {
                    'Accept': 'application/xml',
                    'Authorization': 'Bearer <YOUR_ACCESS_TOKEN>'
                }
            });

            if (response.status === 401) {

                console.log("This only happens with malformed header, expired or revoked token");

                return;
            }

            if (response.status !== 200) {

                console.log(response.statusText);

                return;
            }

            const invoiceXmlData = await response.text();

            console.log(invoiceXmlData);
        }
        """;

    public static IEndpointConventionBuilder MapApiAuthenticationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupRoute);

        endpointGroup.MapPost("/register/secret", RegisterAsync)
            .DisableCookieRedirect()
            .AllowAnonymous()
            .WithMetadata(new IncludeInOpenApiSpecMetadata())
            .WithTags("Auth")
            .WithName("Register")
            .WithSummary("Registers an API client")
            .WithDescription("Registers a new API client for third-party authentication.")
            .Accepts<ApiClientRequest>("application/json")
            .AddOpenApiOperationTransformer(async (operation, context, cancellationToken) =>
            {
                operation.RequestBody = new OpenApiRequestBody
                {
                    Required = true,
                    Description = "The client identifier and secret for the newly registered API client.",
                    Content = new Dictionary<string, OpenApiMediaType>()
                    {
                        ["application/json"] = new OpenApiMediaType
                        {
                            Schema = new OpenApiSchemaReference(nameof(ApiClientRequest), context.Document), 
                        }
                    }
                };

                operation.Security ??= [];

                OpenApiSecuritySchemeReference schemeReference = new(
                    SecuritySchemes.ApiClientRegisterSchemeName, context.Document);

                OpenApiSecurityRequirement securityRequirement = new()
                {
                    [schemeReference] = [],
                };

                operation.Security.Add(securityRequirement);

                operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();

                operation.Extensions["x-codeSamples"] = new JsonNodeExtension(new JsonArray
                {
                    new JsonObject()
                    {
                        ["lang"] = "JavaScript",
                        ["label"] = "SDK",
                        ["source"] = _registerCodeSample
                    }
                });
            });

        endpointGroup.MapPost("/connect/token", ExchangeAsync)
            .DisableCookieRedirect()
            .AllowAnonymous()
            .WithMetadata(new IncludeInOpenApiSpecMetadata())
            .WithTags("Auth")
            .WithName("Exchange")
            .WithSummary("Exchanges credentials for an access token")
            .WithDescription("Exchanges client credentials for an access token.")
            .Accepts<TokenRequest>("application/x-www-form-urlencoded")
            .AddOpenApiOperationTransformer(async (operation, context, cancellationToken) =>
            {
                operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();

                operation.Extensions["x-codeSamples"] = new JsonNodeExtension(new JsonArray
                {
                    new JsonObject()
                    {
                        ["lang"] = "JavaScript",
                        ["label"] = "SDK",
                        ["source"] = _exchangeCodeSample
                    }
                });
            });

        return endpointGroup;
    }

    public static Task TransformApiClientRequestAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
#pragma warning disable IDE0060 // Remove unused parameter
        CancellationToken cancellationToken)
#pragma warning restore IDE0060 // Remove unused parameter
    {
        if (context.JsonTypeInfo.Type != typeof(ApiClientRequest)) return Task.CompletedTask;

        schema!.Properties!["name"] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Description = "The name of the created client",
        };

        schema!.Properties!["scopes"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Array,
            Description = "The permitted scopes of the created client",
            Items = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Enum =
                [
                    AuthenticationUtils.Scopes.ReadInvoices,
                    AuthenticationUtils.Scopes.ReadWarrantyCards,
                    AuthenticationUtils.Scopes.ReadOrders,
                ]
            },
            MinItems = 1,
            UniqueItems = true
        };

        schema.Examples =
        [
            JsonNode.Parse("""
                {
                    "name": "My API client",
                    "scopes": [
                        "invoices.read",
                        "orders.read"
                    ]
                }
                """)!
        ];

        return Task.CompletedTask;
    }

    [ProducesResponseType<ApiClientResponse>(200, "application/json",
        Description = "The client identifier and secret for the newly registered API client.")]
    [ProducesResponseType<ProblemDetails>(400, DefaultProblemDetailsContentType, Description = "The request must use HTTPS.")]
    [ProducesResponseType<ProblemDetails>(401, DefaultProblemDetailsContentType, Description = "The supplied credentials are missing or invalid.")]
    [ProducesResponseType<ProblemDetails>(500, DefaultProblemDetailsContentType, Description = "Internal server error")]
    private static async Task<IResult> RegisterAsync(
        [FromHeader(Name = _authorizationHeaderName)]
        [Description("The Authorization header containing the credentials required to register an API client.")]
        string authorizationHeader,
        [FromBody]
        [Description("The client information to request")]
        ApiClientRequest? request,
        HttpContext httpContext,
        [FromServices] ICustomAuthenticationService customAuthenticationService,
        [FromServices] ICustomersViewLoginDataRepository customersViewLoginDataRepository,
        [FromServices] OpenIddictApplicationManager<ApiApplication> openIddictApplicationManager)
    {
        if (!httpContext.Request.IsHttps)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"HTTPS is required");
        }

        if (request == null)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"Request body cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(request.name))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"Name cannot be empty.");
        }

        if (request.scopes.Length == 0)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"There must be at least 1 scope selected.");
        }

        foreach (string scope in request.scopes)
        {
            bool isValidScope = ValidateScopeIsPartOfExistingScopes(scope);

            if (isValidScope) continue;

            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"'{scope}' is not a valid scope.");
        }

        if (string.IsNullOrEmpty(authorizationHeader)
            || !authorizationHeader.StartsWith(_basicTokenPrefix))
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
        }

        string userCredentialsData = authorizationHeader[_basicTokenPrefix.Length..];

        bool areCredentialsValidBase64 = Base64.IsValid(userCredentialsData);

        if (!areCredentialsValidBase64)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"Credentials must be valid base64 string");
        }

        byte[] unencodedUserCredentialsBytes = Convert.FromBase64String(userCredentialsData);

        string userCredentials = Encoding.UTF8.GetString(unencodedUserCredentialsBytes);

        int userCredentialsSplitIndex = userCredentials.IndexOf(_usernameAndPasswordSplitCharacter);

        if (userCredentialsSplitIndex < 0)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"Credentials must be separated by a colon ('{_usernameAndPasswordSplitCharacter}')");
        }

        string username = userCredentials[..userCredentialsSplitIndex];
        string password = userCredentials[(userCredentialsSplitIndex + 1)..];

        CheckPasswordResult checkPasswordResult
            = await customAuthenticationService.CheckIfCustomerCredentialsExistAsync(username, password);

        if (checkPasswordResult != CheckPasswordResult.Success)
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
        };

        CustomerLoginData? userInCustomersView = await customersViewLoginDataRepository.GetLoginDataByUsernameAsync(username);

        if (userInCustomersView == null)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                detail: GenericErrorDetail);
        }

        string clientId = Guid.NewGuid().ToString("N");
        string clientSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        int userId = userInCustomersView.Id;

        List<string> allApplicationPermissions = new(_defaultApplicationPermissions);

        foreach (string scope in request.scopes)
        {
            string scopePermission = Permissions.Prefixes.Scope + scope;

            allApplicationPermissions.Add(scopePermission);
        }
 
        ApiApplication apiApplication = new()
        {
            UserId = userId,
            ClientId = clientId,
            ClientType = ClientTypes.Confidential,
            DisplayName = request.name,
            Permissions = JsonSerializer.Serialize(allApplicationPermissions),
        };

        await openIddictApplicationManager.CreateAsync(apiApplication, clientSecret);

        ApiClientResponse response = new(clientId, clientSecret);

        return Results.Ok(response);
    }

    [ProducesResponseType<TokenSuccessResponse>(200, "application/json",
        Description = "The access token response.")]
    [ProducesResponseType<ProblemDetails>(400, DefaultProblemDetailsContentType, Description = "The request must use HTTPS.")]
    [ProducesResponseType<ProblemDetails>(401, DefaultProblemDetailsContentType, Description = "The client credentials are missing or invalid.")]
    private static async Task<IResult> ExchangeAsync(
        HttpContext httpContext,
        OpenIddictApplicationManager<ApiApplication> openIddictApplicationManager)
    {
        if (!httpContext.Request.IsHttps)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"HTTPS is required");
        }

        OpenIddictRequest? request = httpContext.GetOpenIddictServerRequest();

        if (request == null || request.ClientId == null) return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);

        if (request.IsClientCredentialsGrantType())
        {
            object? application = await openIddictApplicationManager.FindByClientIdAsync(request.ClientId)
                ?? throw new InvalidOperationException("The application cannot be found.");

            ApiApplication apiApplication = (ApiApplication)application;

            ClaimsIdentity identity = new (
                TokenValidationParameters.DefaultAuthenticationType,
                Claims.Name,
                Claims.Role);

            identity.SetClaim(Claims.Subject, apiApplication.UserId.ToString());
            identity.SetClaim(Claims.Name, await openIddictApplicationManager.GetDisplayNameAsync(apiApplication));

            identity.SetDestinations(static claim => [Destinations.AccessToken]);

            identity.SetScopes(request.GetScopes());

            ClaimsPrincipal claimsPrincipal = new(identity);

            return Results.SignIn(
                claimsPrincipal,
                authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
    }

    private static bool ValidateScopeIsPartOfExistingScopes(string scope)
    {
        return AuthenticationUtils.Scopes.AllScopes.Contains(scope);
    }
}
