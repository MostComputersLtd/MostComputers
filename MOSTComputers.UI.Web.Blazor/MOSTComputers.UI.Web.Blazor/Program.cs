using System.Collections.ObjectModel;
using System.Data;
using System.Security.Cryptography.X509Certificates;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;
using Microsoft.OpenApi;
using MOSTComputers.Services.Authentication;
using MOSTComputers.Services.Authentication.Configuration;
using MOSTComputers.Services.Caching.Configuration;
using MOSTComputers.Services.Currencies;
using MOSTComputers.Services.Currencies.Contracts;
using MOSTComputers.Services.DataAccess.Documents.Configuration;
using MOSTComputers.Services.DataAccess.Products.Configuration;
using MOSTComputers.Services.HTMLAndXMLDataOperations.Configuration;
using MOSTComputers.Services.Identity.Confuguration;
using MOSTComputers.Services.Identity.Models;
using MOSTComputers.Services.Orders.Configuration;
using MOSTComputers.Services.PDF.Configuration;
using MOSTComputers.Services.ProductImageFileManagement.Configuration;
using MOSTComputers.Services.ProductRegister.Configuration;
using MOSTComputers.Services.ProductRegister.Services.Products;
using MOSTComputers.Services.ProductRegister.Services.Products.Contracts;
using MOSTComputers.Services.PromotionFileManagement.Configuration;
using MOSTComputers.Services.SearchStringOrigin.Configuration;
using MOSTComputers.Services.TransactionalFileManagement.Services;
using MOSTComputers.Services.TransactionalFileManagement.Services.Contracts;
using MOSTComputers.UI.Web.Blazor.Authentication;
using MOSTComputers.UI.Web.Blazor.Components;
using MOSTComputers.UI.Web.Blazor.Components._Tests;
using MOSTComputers.UI.Web.Blazor.Components.Account;
using MOSTComputers.UI.Web.Blazor.Components.Home;
using MOSTComputers.UI.Web.Blazor.Components.Orders;
using MOSTComputers.UI.Web.Blazor.Components.ProductEditor.Endpoints;
using MOSTComputers.UI.Web.Blazor.Components.PromotionFileEditor;
using MOSTComputers.UI.Web.Blazor.Components.PromotionGroups;
using MOSTComputers.UI.Web.Blazor.Endpoints;
using MOSTComputers.UI.Web.Blazor.Endpoints.Authentication;
using MOSTComputers.UI.Web.Blazor.Endpoints.Documents;
using MOSTComputers.UI.Web.Blazor.Endpoints.Html;
using MOSTComputers.UI.Web.Blazor.Endpoints.Images;
using MOSTComputers.UI.Web.Blazor.Endpoints.Xml;
using MOSTComputers.UI.Web.Blazor.Endpoints.Json;
using MOSTComputers.UI.Web.Blazor.Logging;
using MOSTComputers.UI.Web.Blazor.Models.Configuration;
using MOSTComputers.UI.Web.Blazor.Services;
using MOSTComputers.UI.Web.Blazor.Services.ExternalXmlImport;
using MOSTComputers.UI.Web.Blazor.Services.ExternalXmlImport.Contracts;
using MOSTComputers.UI.Web.Blazor.Services.Localization;
using MOSTComputers.UI.Web.Blazor.Services.ProductEditor;
using MOSTComputers.UI.Web.Blazor.Services.ProductEditor.Contracts;
using MOSTComputers.UI.Web.Blazor.Services.Xml;
using MOSTComputers.UI.Web.Blazor.Services.Xml.Contracts;
using MOSTComputers.UI.Web.Blazor.Utils;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.Validation.AspNetCore;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Sinks.MSSqlServer;
using ZiggyCreatures.Caching.Fusion;
using static MOSTComputers.UI.Web.Blazor.Utils.AuthenticationUtils;
using static MOSTComputers.UI.Web.Blazor.Utils.OpenApiUtils;
using MOSTComputers.UI.Web.Common.Product;
using MOSTComputers.UI.Web.Common.Promotion;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

const string localDBConnectionStringName = "MostDBNew";
const string most4WebDBConnectionStringName = "MOST4WebDB";

string productDBConnectionString = builder.Configuration.GetConnectionString(localDBConnectionStringName)!;
string most4WebDBConnectionString = builder.Configuration.GetConnectionString(most4WebDBConnectionStringName)!;

const string errorLogsTableName = "ErrorLogs";

string? projectName = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name;

builder.Host.UseSerilog((_, config) =>
{
    ColumnOptions columnOptions = new();

    columnOptions.Store.Remove(StandardColumn.Properties);
    columnOptions.Store.Remove(StandardColumn.MessageTemplate);
    columnOptions.Store.Remove(StandardColumn.SpanId);
    columnOptions.Store.Remove(StandardColumn.TraceId);

    columnOptions.AdditionalColumns = new Collection<SqlColumn>
    {
        new() { ColumnName = "ExceptionType", DataType = SqlDbType.NVarChar, DataLength = 256 },
        new() { ColumnName = "UserName", DataType = SqlDbType.NVarChar, DataLength = 256 },
        new() { ColumnName = "Path", DataType = SqlDbType.NVarChar, DataLength = 256 },
        new() { ColumnName = "LoggerName", DataType = SqlDbType.NVarChar, DataLength = 256 },
        new() { ColumnName = "ApplicationName", DataType = SqlDbType.NVarChar, DataLength = 256 },
        new() { ColumnName = "MachineName", DataType = SqlDbType.NVarChar, DataLength = 64 },
        new() { ColumnName = "RequestId", DataType = SqlDbType.NVarChar, DataLength = 64 },
        new() { ColumnName = "ConnectionId", DataType = SqlDbType.NVarChar, DataLength = 64 },
    };

    config.MinimumLevel.Error()
        .Filter.ByExcluding(
            logEvent => logEvent.Exception is JSDisconnectedException
                || logEvent.Exception is JSException
                || logEvent.Exception is OperationCanceledException
                || logEvent.Exception is TaskCanceledException)
        .Enrich.FromLogContext()
        .Enrich.With(new LoggerNameEnricher("LoggerName"), new ExceptionTypeEnricher("ExceptionType"))
        .Enrich.WithProperty("ApplicationName", projectName ?? "MOSTComputers.UI.Web.Blazor")
        .Enrich.WithProperty("MachineName", Environment.MachineName)
        .WriteTo.MSSqlServer(
            connectionString: productDBConnectionString,
            sinkOptions: new MSSqlServerSinkOptions
            {
                TableName = errorLogsTableName,
                AutoCreateSqlTable = false,
                EnlistInTransaction = false,
            },
            columnOptions: columnOptions);
});

builder.Services.AddHttpClient();

builder.Services.AddFusionCachingServices();

builder.Services.AddDataAccess(productDBConnectionString, most4WebDBConnectionString)
    .AddAllRepositories();

//builder.Services.AddProductServices();

builder.Services.AddCachedProductServices();

builder.Services.AddProductSaveService();

string? productDocumentFileFolderFilePath = builder.Configuration.GetRequiredSection("Directories").GetValue<string>("ProductDocumentDirectory");

if (!Path.IsPathFullyQualified(productDocumentFileFolderFilePath!))
{
    productDocumentFileFolderFilePath = Path.GetFullPath(productDocumentFileFolderFilePath!, builder.Environment.ContentRootPath);
}

builder.Services.AddProductDocumentService(productDocumentFileFolderFilePath!);

builder.Services.AddDocumentRepositories(most4WebDBConnectionString);

string currentDirectory = AppDomain.CurrentDomain.BaseDirectory.Replace('\\', '/');

string? productXslTemplateFilePath = builder.Configuration.GetRequiredSection("Files").GetValue<string>("ProductXslTemplate");

if (!Path.IsPathFullyQualified(productXslTemplateFilePath!))
{
    productXslTemplateFilePath = Path.Combine(currentDirectory, productXslTemplateFilePath!);
}

builder.Services.AddOrderServices();

builder.Services.AddScoped<ICurrencyVATPercentageProvider, CurrencyVATPercentageProvider>();
builder.Services.AddScoped<ICurrencyVATService, CurrencyVATService>();
builder.Services.AddScoped<ICurrencyConversionService, CurrencyConversionService>();

builder.Services.AddLegacyXmlServices();

builder.Services.AddNewProductXmlServices();
builder.Services.AddGroupPromotionXmlServices();
builder.Services.AddInvoiceXmlServices();
builder.Services.AddWarrantyCardXmlServices();
builder.Services.AddOrderXmlServices();

builder.Services.AddLegacyProductHtmlService();

builder.Services.AddNewProductHtmlService(productXslTemplateFilePath!);

builder.Services.AddSearchStringOriginService();

builder.Services.AddSingleton<IEnlistmentManager, EnlistmentManager>();

builder.Services.AddScoped<ITransactionalFileManager, TransactionalFileManager>(serviceProvider =>
{
    return new(serviceProvider.GetRequiredService<IEnlistmentManager>());
});

string? productImageFolderFilePath = builder.Configuration.GetRequiredSection("Directories").GetValue<string>("ProductImageDirectory");

if (!Path.IsPathFullyQualified(productImageFolderFilePath!))
{
    productImageFolderFilePath = Path.GetFullPath(productImageFolderFilePath!, builder.Environment.ContentRootPath);
}

builder.Services.AddProductImageFileManager(productImageFolderFilePath!);

builder.Services.AddLocalProductImageFileManager(productImageFolderFilePath!);

string? promotionFileFolderFilePath = builder.Configuration.GetRequiredSection("Directories").GetValue<string>("PromotionFileDirectory");

if (!Path.IsPathFullyQualified(promotionFileFolderFilePath!))
{
    promotionFileFolderFilePath = Path.GetFullPath(promotionFileFolderFilePath!, builder.Environment.ContentRootPath);
}

builder.Services.AddPromotionFileManager(promotionFileFolderFilePath!);

string? groupPromotionFileFolderFilePath = builder.Configuration.GetRequiredSection("Directories").GetValue<string>("GroupPromotionFileDirectory");

if (!Path.IsPathFullyQualified(groupPromotionFileFolderFilePath!))
{
    groupPromotionFileFolderFilePath = Path.GetFullPath(groupPromotionFileFolderFilePath!, builder.Environment.ContentRootPath);
}

builder.Services.AddGroupPromotionFileManager(groupPromotionFileFolderFilePath!);

string chromeHeadlessForPdfDebuggingUserDataDirectoryPath
    = builder.Configuration.GetRequiredSection("Directories").GetValue<string>("ChromeHeadlessForPdfDebuggingUserDataDirectory")!;

if (!Path.IsPathFullyQualified(chromeHeadlessForPdfDebuggingUserDataDirectoryPath!))
{
    chromeHeadlessForPdfDebuggingUserDataDirectoryPath = Path.GetFullPath(chromeHeadlessForPdfDebuggingUserDataDirectoryPath!, builder.Environment.ContentRootPath);
}

ChromeHeadlessInstanceOptions chromeHeadlessInstanceOptions = new()
{
    DebuggingPortNumber = builder.Configuration.GetRequiredSection("Ports").GetValue<int>("ChromeHeadlessForPdfDebuggingPortNumber")!,
    LocalUserDataDirectoryPath = chromeHeadlessForPdfDebuggingUserDataDirectoryPath!,
};

string? htmlInvoiceTemplateFilePath = builder.Configuration.GetRequiredSection("Files").GetValue<string>("HtmlInvoiceTemplate");

if (!Path.IsPathFullyQualified(htmlInvoiceTemplateFilePath!))
{
    htmlInvoiceTemplateFilePath = Path.Combine(currentDirectory, htmlInvoiceTemplateFilePath!);
}

string? htmlWarrantyCardWithoutPricesTemplateFilePath = builder.Configuration.GetRequiredSection("Files").GetValue<string>("HtmlWarrantyCardWithoutPricesTemplate");

if (!Path.IsPathFullyQualified(htmlWarrantyCardWithoutPricesTemplateFilePath!))
{
    htmlWarrantyCardWithoutPricesTemplateFilePath = Path.Combine(currentDirectory, htmlWarrantyCardWithoutPricesTemplateFilePath!);
}

string? htmlHomeOfferTemplateFilePath = builder.Configuration.GetRequiredSection("Files").GetValue<string>("HtmlHomeOfferTemplate");

if (!Path.IsPathFullyQualified(htmlHomeOfferTemplateFilePath!))
{
    htmlHomeOfferTemplateFilePath = Path.Combine(currentDirectory, htmlHomeOfferTemplateFilePath!);
}

builder.Services.AddPdfInvoiceGeneratorFromDataServices(htmlInvoiceTemplateFilePath!, chromeHeadlessInstanceOptions);
builder.Services.AddPdfWarrantyCardWithoutPricesGeneratorFromDataServices(htmlWarrantyCardWithoutPricesTemplateFilePath!, chromeHeadlessInstanceOptions);
builder.Services.AddPdfHomeOfferServices(htmlHomeOfferTemplateFilePath!, chromeHeadlessInstanceOptions);

builder.Services.AddScoped<IProductSearchService, ProductSearchService>();

//IConfigurationSection legacyPricelistOptionsConfigurationSection = builder.Configuration
//    .GetRequiredSection("ExternalDataPaths")
//    .GetRequiredSection("LegacyPricelistSite");

IConfigurationSection legacyPricelistOptionsConfigurationSection = builder.Configuration
    .GetRequiredSection("Files")
    .GetRequiredSection("LegacyPricelistSiteCopiedFiles");

builder.Services.Configure<LegacyPricelistSiteOptions>(legacyPricelistOptionsConfigurationSection);

builder.Services.TryAddSingleton<IProductXmlProvidingService, ProductXmlProvidingService>();

builder.Services.TryAddKeyedScoped<MOSTComputers.Services.DataToXmlConversion.Services.Contracts.IProductToXmlService, MOSTComputers.Services.DataToXmlConversion.Services.ProductToXmlService>("MOSTComputers.UI.Web.Blazor.ProductToXmlService");
builder.Services.AddScoped<MOSTComputers.Services.DataToXmlConversion.Services.Contracts.IProductToXmlService, MOSTComputers.Services.DataToXmlConversion.Services.Cached.CachedProductToXmlService>(context =>
{
    MOSTComputers.Services.DataToXmlConversion.Services.Contracts.IProductToXmlService innerService = context.GetRequiredKeyedService<MOSTComputers.Services.DataToXmlConversion.Services.Contracts.IProductToXmlService>("MOSTComputers.UI.Web.Blazor.ProductToXmlService");
    //ICache<string> cache = context.GetRequiredService<ICache<string>>();
    IFusionCache fusionCache = context.GetRequiredService<IFusionCache>();

    return new MOSTComputers.Services.DataToXmlConversion.Services.Cached.CachedProductToXmlService(
        innerService,
        //cache,
        fusionCache);
});

builder.Services.TryAddScoped<IInvoiceToXmlService, InvoiceToXmlService>();
builder.Services.TryAddScoped<IWarrantyCardToXmlService, WarrantyCardToXmlService>();

builder.Services.TryAddScoped<IProductEditorDataService, ProductEditorDataService>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(60);
        options.DisconnectedCircuitMaxRetained = 1000;
    })
    //.AddHubOptions(options =>
    //{
    //    options.ClientTimeoutInterval = TimeSpan.FromSeconds(3);
    //    options.HandshakeTimeout = TimeSpan.FromSeconds(3);
    //    options.KeepAliveInterval = TimeSpan.FromSeconds(3);
    //})
    .AddCircuitOptions(options =>
    {
        options.DetailedErrors = true;
    });
//.AddInteractiveWebAssemblyComponents();

builder.Services.AddScoped<UserActivityTrackerService>();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityUserAccessor>();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, PersistingRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = IdentityConstants.ApplicationScheme;
})
    .AddApplicationCookie()
    .Configure(options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.IsEssential = true;

        //options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
        //options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromDays(1);
        options.SlidingExpiration = false;

        options.LoginPath = "/account/login";
        options.AccessDeniedPath = "/account/accessDenied";

        options.Events = new()
        {
            OnSigningIn = context =>
            {
                bool isAdmin = context.Principal?.IsInRole("Admin") ?? false;
                bool isProductEditor = context.Principal?.IsInRole("ProductEditor") ?? false;
                bool isXmlRelationEditor = context.Principal?.IsInRole("XmlRelationEditor") ?? false;

                TimeSpan authTicketExpirationTime = TimeSpan.FromMinutes(30);

                if (isAdmin || isProductEditor || isXmlRelationEditor)
                {
                    authTicketExpirationTime = TimeSpan.FromDays(1);
                }

                DateTimeOffset utcNow = TimeProvider.System.GetUtcNow();

                context.Properties.ExpiresUtc = utcNow.Add(authTicketExpirationTime);

                return Task.CompletedTask;
            },
        //     OnRedirectToLogin = ctx =>
        //     {
        //         ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        //         return Task.CompletedTask;
        //     },
        //     OnRedirectToAccessDenied = ctx =>
        //     {
        //         ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        //         return Task.CompletedTask;
        //     }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Cookie, policy =>
    {
        policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme);

        policy.RequireAuthenticatedUser();
    })
    .AddPolicy(Policies.ReadInvoices, policy =>
    {
        policy.AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme, IdentityConstants.ApplicationScheme);

        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new DocumentReadRequirement()
        {
            Type = DocumentReadRequirement.DocumentType.Invoice,
        });
    })
    .AddPolicy(Policies.ReadInvoiceResource, policy =>
    {
        policy.AddRequirements(new InvoiceReadResourceRequirement());
    })
    .AddPolicy(Policies.ReadWarrantyCards, policy =>
    {
        policy.AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme, IdentityConstants.ApplicationScheme);

        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new DocumentReadRequirement()
        {
            Type = DocumentReadRequirement.DocumentType.WarrantyCard,
        });
    })
    .AddPolicy(Policies.ReadWarrantyCardResource, policy =>
    {
        policy.AddRequirements(new WarrantyCardReadResourceRequirement());
    })
    .AddPolicy(Policies.ReadOrderPageComponents, policy =>
    {
        policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme);

        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new OrderReadRequirement());
    })
    .AddPolicy(Policies.ReadOrders, policy =>
    {
        policy.AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme, IdentityConstants.ApplicationScheme);

        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new OrderReadRequirement());
    })
    .AddPolicy(Policies.ReadOrderResource, policy =>
    {
        policy.AddRequirements(new OrderReadResourceRequirement());
    });

builder.Services.AddScoped<IAuthorizationHandler, DocumentReadHandler>();
builder.Services.AddScoped<IAuthorizationHandler, InvoiceReadResourceHandler>();
builder.Services.AddScoped<IAuthorizationHandler, WarrantyCardReadResourceHandler>();
builder.Services.AddScoped<IAuthorizationHandler, OrderReadHandler>();
builder.Services.AddScoped<IAuthorizationHandler, OrderReadResourceHandler>();

builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 1;
    options.Password.RequiredUniqueChars = 1;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
});

builder.Services.AddCustomIdentityWithPasswordsTableOnly(productDBConnectionString)
    .AddSignInManager();
    // .AddDefaultTokenProviders();

builder.Services.AddCustomerUsersRepository(most4WebDBConnectionString);

builder.Services.AddUserAuthServices(productDBConnectionString);

builder.Services.AddOpenIddictToDatabase()
    .AddServer(options =>
    {
        options.SetTokenEndpointUris("api/auth/connect/token");

        options.AllowClientCredentialsFlow();

        options.SetAccessTokenLifetime(TimeSpan.FromMinutes(30));

#if DEBUG
        // if (builder.Environment.IsDevelopment())
        // {
            options.AddDevelopmentEncryptionCertificate()
                .AddDevelopmentSigningCertificate();
        // }
#else
        // else
        // {
            using X509Store certificateStore = new(StoreName.My, StoreLocation.LocalMachine);

            certificateStore.Open(OpenFlags.ReadOnly);

            X509Certificate2Collection encryptionCertificates = certificateStore.Certificates.Find(
                X509FindType.FindBySubjectDistinguishedName,
                "CN=portal.mostbg.com Server Encryption Certificate",
                false);

            foreach (X509Certificate2 encryptionCertificate in encryptionCertificates)
            {
                options.AddEncryptionCertificate(encryptionCertificate);
            }

            X509Certificate2Collection signingCertificates = certificateStore.Certificates.Find(
                X509FindType.FindBySubjectDistinguishedName,
                "CN=portal.mostbg.com Server Signing Certificate",
                false);

            foreach (X509Certificate2 signingCertificate in signingCertificates)
            {
                options.AddSigningCertificate(signingCertificate);
            }
        // }
#endif

        options.UseAspNetCore()
           .EnableTokenEndpointPassthrough();
    })
    .AddValidation(options =>
    {
        options.UseLocalServer();
        options.UseAspNetCore();
    });

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        HttpRequest request = context.HttpContext.Request;

        context.ProblemDetails.Instance = $"{request.Method} {request.Scheme}://{request.Host}{request.PathBase}{request.Path}";

        context.ProblemDetails.Extensions.TryAdd("requestId", context.HttpContext.TraceIdentifier);
        context.ProblemDetails.Extensions.TryAdd("connectionId", context.HttpContext.Connection.Id);
    };
});

ServiceDescriptor originalDescriptor =
    builder.Services.Single(x => x.ServiceType == typeof(IProblemDetailsWriter));

builder.Services.Remove(originalDescriptor);

if (originalDescriptor.ImplementationType != null)
{
    builder.Services.AddKeyedSingleton(
        typeof(IProblemDetailsWriter),
        CustomJsonProblemDetailsWriter.DefaultProblemDetailsWriterKey,
        originalDescriptor.ImplementationType);
}
else if (originalDescriptor.ImplementationFactory != null)
{
    builder.Services.AddKeyedSingleton(
        typeof(IProblemDetailsWriter),
        CustomJsonProblemDetailsWriter.DefaultProblemDetailsWriterKey,
        (serviceProvider, _) => originalDescriptor.ImplementationFactory(serviceProvider));
}
else
{
    builder.Services.AddKeyedSingleton(
        typeof(IProblemDetailsWriter),
        CustomJsonProblemDetailsWriter.DefaultProblemDetailsWriterKey,
        originalDescriptor.ImplementationInstance!);
}

builder.Services.TryAddEnumerable(
    ServiceDescriptor.Singleton<IProblemDetailsWriter, CustomJsonProblemDetailsWriter>());

builder.Services.AddSingleton<IEmailSender<PasswordsTableOnlyUser>, IdentityNoOpEmailSender>();

//builder.Services.AddRateLimiter(options =>
//{
//    options.AddPolicy("getFullProductXmlPolicy", httpContext =>
//    {
//        string remoteIpAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

//        return RateLimitPartition.GetFixedWindowLimiter(
//            partitionKey: remoteIpAddress,
//            factory: partition => new FixedWindowRateLimiterOptions
//            {
//                PermitLimit = 20,
//                Window = TimeSpan.FromMinutes(1),
//                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
//                QueueLimit = 0,
//                AutoReplenishment = true,
//            });
//    });
//});

builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;

    options.ShouldInclude = apiDescription =>
    {
        foreach (object metadata in apiDescription.ActionDescriptor.EndpointMetadata)
        {
            if (metadata is IncludeInOpenApiSpecMetadata)
            {
                return true;
            }
        }

        return false;
    };

    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Info = new()
        {
            Title = DocumentTitle,
            Version = "v1",
            Description = DocumentDescription,
        };

        if (document.Tags != null)
        {
            document.Tags = new HashSet<OpenApiTag>(document.Tags.OrderBy(x => x.Name));
        }

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();  

        document.Components.SecuritySchemes[SecuritySchemes.CookieApplicationSchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = ".AspNetCore.Identity.Application",
        };

        document.Components.SecuritySchemes[SecuritySchemes.ApiClientRegisterSchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "basic",
        };

        document.Components.SecuritySchemes[SecuritySchemes.ApiClientSchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.OAuth2,
            Flows = new OpenApiOAuthFlows()
            {
                ClientCredentials = new()
                {
                    TokenUrl = new Uri("/api/auth/connect/token", UriKind.Relative),
                    Scopes = new Dictionary<string, string>()
                    {
                        [Scopes.ReadInvoices] = "Allows user to read relevant invoices",
                        [Scopes.ReadWarrantyCards] = "Allows user to read relevant warranty cards",
                        [Scopes.ReadOrders] = "Allows user to read relevant orders",
                    },
                },
            }
        };

        return Task.CompletedTask;
    });

    options.AddOperationTransformer<SecurityRequirementOperationTransformer>();

    options.AddSchemaTransformer(ApiAuthenticationEndpoints.TransformApiClientRequestAsync);
});

builder.Services.AddLocalization();

// TEMPORARY
//builder.Services.AddSingleton<_Temp_TransferDataTests.SaveService>();
builder.Services.AddScoped<ApplicationDataSyncService>();

builder.Services.AddScoped<ValidationMessagesLocalizer>();

builder.Services.AddScoped<ProductDataService>();
builder.Services.AddScoped<GroupPromotionsDisplayDataService>();

WebApplication app = builder.Build();

app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("UserName", httpContext.User?.Identity?.Name);
        diagnosticContext.Set("RequestId", httpContext.TraceIdentifier);
        diagnosticContext.Set("Path", httpContext.Request.Path);
    };
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging(); 
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.MapOpenApi("/openapi/{documentName}.json");
app.MapOpenApi("/openapi/{documentName}.yml");

app.MapScalarApiReference(options =>
{
    options.Title = "Portal - MOST Computers API Reference";
    options.DarkMode = true;
    options.Theme = ScalarTheme.Mars;
    //options.WithDefaultHttpClient(ScalarTarget.JavaScript, ScalarClient.Fetch);
    options.ShowDeveloperTools = app.Environment.IsDevelopment() ? DeveloperToolsVisibility.Never : DeveloperToolsVisibility.Never;
    options.Authentication = new ScalarAuthenticationOptions()
    {
        PreferredSecuritySchemes = [
            SecuritySchemes.ApiClientSchemeName,
        ],

        SecuritySchemes = new Dictionary<string, ScalarSecurityScheme>()
        {
            [SecuritySchemes.CookieApplicationSchemeName] = new ScalarApiKeySecurityScheme()
            {
                Name = Microsoft.Net.Http.Headers.HeaderNames.Cookie,
                Description = "Basic", 
            },

            [SecuritySchemes.ApiClientRegisterSchemeName] = new ScalarHttpSecurityScheme()
            {
                Username = "",
                Password = "",
            },

            [SecuritySchemes.ApiClientSchemeName] = new ScalarOAuth2SecurityScheme()
            {
                Flows = new()
                {
                    ClientCredentials = new()
                    {
                        TokenUrl = "/api/auth/connect/token",
                        SelectedScopes = [Scopes.ReadInvoices, Scopes.ReadWarrantyCards, Scopes.ReadOrders],
                    }
                },

                DefaultScopes = [Scopes.ReadInvoices, Scopes.ReadWarrantyCards, Scopes.ReadOrders],
            }
        },
    };
});

app.UseHttpsRedirection();

app.MapStaticAssets();
app.UseAntiforgery();

app.UseRequestLocalization(options =>
{
    string defaultCulture = "en-US";

    string[] supportedCultures = [defaultCulture];

    options.SetDefaultCulture(defaultCulture);
    options.AddSupportedCultures(supportedCultures);
    options.AddSupportedUICultures(supportedCultures);
});

RazorComponentsEndpointConventionBuilder razorEndpointBuilder = app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    //.AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(MOSTComputers.UI.Web.Blazor.Client._Imports).Assembly);

// Add additional endpoints required by the Identity /account Razor components.
app.MapAdditionalIdentityEndpoints();
app.MapApiAuthenticationEndpoints();

app.MapProductXmlEndpoints();
app.MapPromotionGroupXmlEndpoints();
app.MapInvoiceXmlEndpoints();
app.MapWarrantyCardXmlEndpoints();
app.MapOrderXmlEndpoints();
app.MapSitemapEndpoints();

app.MapGroupPromotionHtmlEndpoints();

app.MapPdfInvoiceDataEndpoints();
app.MapPdfWarrantyCardDataWithoutPricesEndpoints();
app.MapProductDocumentEndpoints();

app.MapProductImageDataEndpoints();
app.MapProductImageFileDataEndpoints();
app.MapGroupPromotionImageFileDataEndpoints();
app.MapPromotionFileDataEndpoints();

app.MapGroupPromotionJsonDataEndpoints();

app.MapProductDataComponentEndpoints(razorEndpointBuilder);
app.MapPromotionGroupPageComponentEndpoints();
app.MapPromotionFileEditorPageComponentEndpoints();
app.MapOrdersPageComponentEndpoints();
app.MapProductEditorPageComponentEndpoints();

app.Run();
