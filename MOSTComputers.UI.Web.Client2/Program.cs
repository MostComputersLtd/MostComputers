using MOSTComputers.Services.Caching.Configuration;
using MOSTComputers.Services.Currencies;
using MOSTComputers.Services.Currencies.Contracts;
using MOSTComputers.Services.DataAccess.Products.Configuration;
using MOSTComputers.Services.DataToXmlConversion.Services;
using MOSTComputers.Services.DataToXmlConversion.Services.Contracts;
using MOSTComputers.Services.HTMLAndXMLDataOperations.Configuration;
using MOSTComputers.Services.ProductImageFileManagement.Configuration;
using MOSTComputers.Services.ProductRegister.Configuration;
using MOSTComputers.Services.ProductRegister.Services;
using MOSTComputers.Services.ProductRegister.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Services.ProductProperties;
using MOSTComputers.Services.ProductRegister.Services.ProductProperties.Contacts;
using MOSTComputers.Services.ProductRegister.Services.Products;
using MOSTComputers.Services.ProductRegister.Services.Products.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using MOSTComputers.Services.PromotionFileManagement.Configuration;
using MOSTComputers.Services.SearchStringOrigin.Configuration;
using MOSTComputers.Services.TransactionalFileManagement.Services;
using MOSTComputers.Services.TransactionalFileManagement.Services.Contracts;
using MOSTComputers.UI.Web.Client2.Endpoints.Images;
using MOSTComputers.UI.Web.Client2.Endpoints.Html;
using MOSTComputers.UI.Web.Client2.Components;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

const string localDBConnectionStringName = "MostDBNew";
const string most4WebDBConnectionStringName = "MOST4WebDB";

string productDBConnectionString = builder.Configuration.GetConnectionString(localDBConnectionStringName)!;
string most4WebDBConnectionString = builder.Configuration.GetConnectionString(most4WebDBConnectionStringName)!;

//builder.Services.AddHttpClient();
builder.Services.AddHttpContextAccessor();

builder.Services.AddFusionCachingServices();

builder.Services.AddDataAccess(productDBConnectionString, most4WebDBConnectionString)
    .AddAllRepositories();

//builder.Services.AddProductServices();

builder.Services.AddCachedProductService();
builder.Services.AddCachedProductWorkStatusesService();
builder.Services.AddCachedCategoryService();
builder.Services.AddCachedManufacturerService();
builder.Services.AddCachedProductImageFileReadService();
builder.Services.AddCachedPromotionService();

builder.Services.AddScoped<IProductCharacteristicService, ProductCharacteristicService>();
builder.Services.AddScoped<IProductPropertyCrudService, ProductPropertyCrudService>();

builder.Services.AddScoped<IExchangeRateService, ExchangeRateService>();

builder.Services.AddScoped<IOriginalLocalChangesReadService, OriginalLocalChangesReadService>();

builder.Services.AddScoped<IProductSearchService, ProductSearchService>();

builder.Services.AddScoped<IGroupPromotionReadService, GroupPromotionReadService>();
builder.Services.AddScoped<IGroupPromotionImageFileDataService, GroupPromotionImageFileDataService>();
builder.Services.AddScoped<IGroupPromotionImageFileService, GroupPromotionImageFileService>();

builder.Services.AddScoped<ITransactionExecuteService, TransactionExecuteService>();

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

string? groupPromotionFileFolderFilePath = builder.Configuration.GetRequiredSection("Directories").GetValue<string>("GroupPromotionFileDirectory");

if (!Path.IsPathFullyQualified(groupPromotionFileFolderFilePath!))
{
    groupPromotionFileFolderFilePath = Path.GetFullPath(groupPromotionFileFolderFilePath!, builder.Environment.ContentRootPath);
}

builder.Services.AddGroupPromotionFileManager(groupPromotionFileFolderFilePath!);

builder.Services.AddScoped<ICurrencyVATPercentageProvider, CurrencyVATPercentageProvider>();
builder.Services.AddScoped<ICurrencyVATService, CurrencyVATService>();
builder.Services.AddScoped<ICurrencyConversionService, CurrencyConversionService>();

// Add services to the container.
builder.Services.AddRazorComponents();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>();

app.MapProductImageFileDataEndpoints();
app.MapGroupPromotionImageFileDataEndpoints();
app.MapGroupPromotionHtmlEndpoints();

app.Run();
