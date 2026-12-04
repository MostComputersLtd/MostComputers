using HtmlAgilityPack;
using MOSTComputers.Models.Common;
using MOSTComputers.Services.PDF.Models.HomeOffers;
using MOSTComputers.Services.PDF.Services.Contracts;
using PuppeteerSharp;
using PuppeteerSharp.Media;
using static MOSTComputers.Services.PDF.Utils.CurrencyBasicOperationUtils;
using static MOSTComputers.Services.PDF.Utils.CurrencyToWordsConversionUtils;
using static MOSTComputers.Services.PDF.Utils.HtmlBasicOperationUtils;

namespace MOSTComputers.Services.PDF.Services;

internal sealed class NEW_PdfHomeOfferFileGeneratorServiceWithHtmlTemplate : IPdfHomeOfferFileGeneratorService
{
    private sealed class PdfPrintData
    {
        internal required HtmlDocument Document { get; init; }
        internal required MarginOptions MarginOptions { get; init; }
        internal required string HeaderHtml { get; init; }
        internal required string FooterHtml { get; init; }
    }

    public NEW_PdfHomeOfferFileGeneratorServiceWithHtmlTemplate(
        string htmlTemplateFilePath,
        IBrowserProviderService browserProviderService)
    {
        _htmlTemplateFilePath = htmlTemplateFilePath;
        _browserProviderService = browserProviderService;
    }

    private readonly string _htmlTemplateFilePath;
    private readonly IBrowserProviderService _browserProviderService;

    private const string _pdfHeaderStyleElementId = "homeOfferTemplateHeaderStyle";
    private const string _pdfFooterStyleElementId = "homeOfferTemplateFooterStyle";

    private const string _homeOfferTemplateBodyElementId = "homeOfferTemplateBody";
    private const string _homeOfferTemplateBodyBackgroundDarkerClassName = "homeOfferTemplateBodyBackgroundDarker";
    private const string _homeOfferTemplateElementId = "homeOfferTemplateContainer_original";

    private const string _homeOfferTemplateOfferNumberElementId = "homeOfferTemplateOfferNumber";
    private const string _homeOfferTemplateOfferDateElementId = "homeOfferTemplateOfferDate";

    private const string _homeOfferItemGridElementId = "homeOfferTemplateItemGrid";

    private const string _homeOfferTemplateItemElementIdPrefix = "homeOfferTemplateItem";
    private const string _homeOfferTemplateItemIdElementIdPrefix = "homeOfferTemplateItemId";

    private const string _homeOfferTemplateItemNameElementIdPrefix = "homeOfferTemplateItemName";
    private const string _homeOfferTemplateItemNameTextElementName = "homeOfferTemplateItemNameText";
    private const string _homeOfferTemplateItemSpecLinkElementName = "homeOfferTemplateItemSpecLink";

    private const string _homeOfferTemplateItemQuantityElementIdPrefix = "homeOfferTemplateItemQuantity";

    private const string _homeOfferTemplateItemPricePerUnitElementIdPrefix = "homeOfferTemplateItemPricePerUnit";

    private const string _homeOfferTemplateItemTotalPriceElementIdPrefix = "homeOfferTemplateItemTotalPrice";
    private const string _homeOfferTemplateItemTotalPriceTextElementName = "homeOfferTemplateItemTotalPriceText";
    private const string _homeOfferTemplateItemTotalPriceWithVatTextElementName = "homeOfferTemplateItemTotalPriceWithVatText";

    private const string _homeOfferTemplateTotalNetPriceElementId = "homeOfferTemplateTotalNetPrice";
    private const string _homeOfferTemplateTotalVatPriceElementId = "homeOfferTemplateTotalVatPrice";
    private const string _homeOfferTemplateTotalPriceElementId = "homeOfferTemplateTotalPrice";
    private const string _homeOfferTemplateAdditionalInfoElementId = "homeOfferTemplateAdditionalInfo";

    private const string _homeOfferTemplateItemLastClass = "last";

    public async Task CreateHomeOfferPdfAndSaveAsync(HomeOfferData homeOfferData, string destinationFilePath)
    {
        PdfPrintData pdfPrintData = CreateHtmlDocumentFromTemplateWithData(homeOfferData);

        await ConvertHtmlToPDFAndSaveAsync(pdfPrintData, homeOfferData, destinationFilePath);
    }

    public async Task<byte[]> CreateHomeOfferPdfAsync(HomeOfferData homeOfferData)
    {
        PdfPrintData pdfPrintData = CreateHtmlDocumentFromTemplateWithData(homeOfferData);

        return await ConvertHtmlToPDFAndGetDataAsync(pdfPrintData, homeOfferData);
    }

    public async Task<Stream> CreateHomeOfferPdfAndGetStreamAsync(HomeOfferData homeOfferData)
    {
        PdfPrintData pdfPrintData = CreateHtmlDocumentFromTemplateWithData(homeOfferData);

        return await ConvertHtmlToPDFAndGetStreamAsync(pdfPrintData, homeOfferData);
    }

    private PdfPrintData CreateHtmlDocumentFromTemplateWithData(HomeOfferData homeOfferData)
    {
        string currencyString = GetCurrencyString(Currency.EUR);

        HtmlDocument htmlDocument = new();
        htmlDocument.Load(_htmlTemplateFilePath);

        HtmlNode bodyNode = htmlDocument.DocumentNode.SelectSingleNode("//body");

        MarginOptions marginOptions = new()
        {
            Top = bodyNode.GetAttributeValue("data-pdf-margin-top", "0"),
            Right = bodyNode.GetAttributeValue("data-pdf-margin-right", "0"),
            Bottom = bodyNode.GetAttributeValue("data-pdf-margin-bottom", "0"),
            Left = bodyNode.GetAttributeValue("data-pdf-margin-left", "0")
        };

        HtmlNode headerNode = bodyNode.SelectSingleNode("./header");
        HtmlNode footerNode = bodyNode.SelectSingleNode("./footer");

        HtmlNode headerStyleNode = htmlDocument.DocumentNode.SelectSingleNode($"//style[@id='{_pdfHeaderStyleElementId}']");
        HtmlNode footerStyleNode = htmlDocument.DocumentNode.SelectSingleNode($"//style[@id='{_pdfFooterStyleElementId}']");

        ChangeHtmlElementInnerHtml(htmlDocument, _homeOfferTemplateOfferNumberElementId, homeOfferData.OfferNumber);

        string headerHtml = headerStyleNode.OuterHtml + headerNode.OuterHtml;
        string footerHtml = footerStyleNode.OuterHtml + footerNode.OuterHtml;

        headerNode.Remove();
        footerNode.Remove();

        headerStyleNode.Remove();
        footerStyleNode.Remove();

        string offerDateAsString = homeOfferData.Date is not null
            ? homeOfferData.Date.Value.ToString("dd.MM.yyyy")
            : string.Empty;

        string additionalInfo = homeOfferData.AdditionalInfo ?? string.Empty;

        ChangeHtmlElementInnerHtml(htmlDocument, _homeOfferTemplateOfferDateElementId, offerDateAsString);
        ChangeHtmlElementInnerHtml(htmlDocument, _homeOfferTemplateAdditionalInfoElementId, additionalInfo);

        decimal totalPriceWithoutVat = 0M;
        decimal totalPriceChargedFromVat = 0M;
        decimal totalPrice = 0M;

        foreach (HomeOfferItemData itemData in homeOfferData.Items)
        {
            totalPriceWithoutVat += itemData.LineNetPrice;
            totalPriceChargedFromVat += itemData.LineVatPrice;
            totalPrice += itemData.LineTotalPrice;
        }

        AddItemsAndSummaryToHomeOfferList(homeOfferData, currencyString, htmlDocument);

        string totalPriceWithoutVatString = GetCurrencyStringFromPrice(RoundCurrency(totalPriceWithoutVat), currencyString, true);
        string totalPriceChargedFromVatString = GetCurrencyStringFromPrice(RoundCurrency(totalPriceChargedFromVat), currencyString, true);
        string totalPriceString = GetCurrencyStringFromPrice(RoundCurrency(totalPrice), currencyString, true);

        ChangeHtmlElementInnerHtml(htmlDocument, _homeOfferTemplateTotalNetPriceElementId, totalPriceWithoutVatString);
        ChangeHtmlElementInnerHtml(htmlDocument, _homeOfferTemplateTotalVatPriceElementId, totalPriceChargedFromVatString);
        ChangeHtmlElementInnerHtml(htmlDocument, _homeOfferTemplateTotalPriceElementId, totalPriceString);

        ChangeHtmlElement(htmlDocument, _homeOfferTemplateBodyElementId, x =>
        {
            x.RemoveClass(_homeOfferTemplateBodyBackgroundDarkerClassName);
        });

        return new PdfPrintData()
        {
            Document = htmlDocument,
            MarginOptions = marginOptions,
            HeaderHtml = headerHtml,
            FooterHtml = footerHtml,
        };
    }

    private static void AddItemsAndSummaryToHomeOfferList(
        HomeOfferData homeOfferData,
        string currencyString,
        HtmlDocument document)
    {
        string originalHomeOfferTemplateItemElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemElementIdPrefix, 0);
        string originalHomeOfferTemplateItemIdElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemIdElementIdPrefix, 0);
        string originalHomeOfferTemplateItemNameElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemNameElementIdPrefix, 0);
        string originalHomeOfferTemplateItemQuantityElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemQuantityElementIdPrefix, 0);
        string originalHomeOfferTemplateItemPricePerUnitElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemPricePerUnitElementIdPrefix, 0);
        string originalHomeOfferTemplateItemTotalPriceElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemTotalPriceElementIdPrefix, 0);

        HtmlNode homeOfferItemGrid = document.GetElementbyId(_homeOfferItemGridElementId);
        HtmlNode originalHomeOfferTemplateItem = document.GetElementbyId(originalHomeOfferTemplateItemElementId);

        originalHomeOfferTemplateItem.Remove();

        for (int i = 0; i < homeOfferData.Items.Count; i++)
        {
            HomeOfferItemData itemData = homeOfferData.Items[i];
            HtmlNode homeOfferItemCopy = originalHomeOfferTemplateItem.CloneNode(true);

            bool isLast = i == homeOfferData.Items.Count - 1;

            if (isLast)
            {
                homeOfferItemCopy.AddClass(_homeOfferTemplateItemLastClass);
            }

            string pricePerUnitString = GetCurrencyStringFromPrice(RoundCurrency(itemData.PricePerUnit), currencyString, true);

            string netPriceString = GetCurrencyStringFromPrice(RoundCurrency(itemData.LineNetPrice), currencyString, true);
            string totalPriceString = GetCurrencyStringFromPrice(RoundCurrency(itemData.LineTotalPrice), currencyString, true);

            string newHomeOfferTemplateItemElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemElementIdPrefix, i);
            string newHomeOfferTemplateItemIdElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemIdElementIdPrefix, i);
            string newHomeOfferTemplateItemNameElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemNameElementIdPrefix, i);
            string newHomeOfferTemplateItemQuantityElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemQuantityElementIdPrefix, i);
            string newHomeOfferTemplateItemPricePerUnitElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemPricePerUnitElementIdPrefix, i);
            string newHomeOfferTemplateItemTotalPriceElementId = GetIdForNodeInListFromIndex(_homeOfferTemplateItemTotalPriceElementIdPrefix, i);

            ChangeHtmlElementInnerHtml(homeOfferItemCopy, originalHomeOfferTemplateItemIdElementId, itemData.ProductId.ToString());

            HtmlNode nameElement = homeOfferItemCopy.ChildNodes.First(x => x.Id == originalHomeOfferTemplateItemNameElementId);

            HtmlNode nameTextElement = nameElement.ChildNodes.First(
                node => node.GetAttributeValue("name", string.Empty) == _homeOfferTemplateItemNameTextElementName);

            HtmlNode specLinkElement = nameElement.ChildNodes.First(
                node => node.GetAttributeValue("name", string.Empty) == _homeOfferTemplateItemSpecLinkElementName);

            nameTextElement.InnerHtml = itemData.ProductName ?? string.Empty;
            specLinkElement.SetAttributeValue("href", itemData.ProductSpecUrl);

            ChangeHtmlElementInnerHtml(homeOfferItemCopy, originalHomeOfferTemplateItemQuantityElementId, itemData.Quantity.ToString());
            ChangeHtmlElementInnerHtml(homeOfferItemCopy, originalHomeOfferTemplateItemPricePerUnitElementId, pricePerUnitString);

            HtmlNode totalPriceElement = homeOfferItemCopy.ChildNodes.First(x => x.Id == originalHomeOfferTemplateItemTotalPriceElementId);

            HtmlNode totalPriceTextElement = totalPriceElement.ChildNodes.First(
                node => node.GetAttributeValue("name", string.Empty) == _homeOfferTemplateItemTotalPriceTextElementName);

            HtmlNode totalPriceWithVatTextElement
                = totalPriceElement.SelectSingleNode($".//*[@name='{_homeOfferTemplateItemTotalPriceWithVatTextElementName }']");

            totalPriceTextElement.InnerHtml = netPriceString;
            totalPriceWithVatTextElement.InnerHtml = totalPriceString;

            ChangeHtmlElement(homeOfferItemCopy, originalHomeOfferTemplateItemElementId, x => x.Id = newHomeOfferTemplateItemElementId);
            ChangeHtmlElement(homeOfferItemCopy, originalHomeOfferTemplateItemIdElementId, x => x.Id = newHomeOfferTemplateItemIdElementId);
            ChangeHtmlElement(homeOfferItemCopy, originalHomeOfferTemplateItemNameElementId, x => x.Id = newHomeOfferTemplateItemNameElementId);
            ChangeHtmlElement(homeOfferItemCopy, originalHomeOfferTemplateItemQuantityElementId, x => x.Id = newHomeOfferTemplateItemQuantityElementId);
            ChangeHtmlElement(homeOfferItemCopy, originalHomeOfferTemplateItemPricePerUnitElementId, x => x.Id = newHomeOfferTemplateItemPricePerUnitElementId);
            ChangeHtmlElement(homeOfferItemCopy, originalHomeOfferTemplateItemTotalPriceElementId, x => x.Id = newHomeOfferTemplateItemTotalPriceElementId);

            homeOfferItemGrid.AppendChild(homeOfferItemCopy);
        }
    }

    private async Task ConvertHtmlToPDFAndSaveAsync(
        PdfPrintData pdfPrintData,
        HomeOfferData homeOfferData,
        string destinationFilePath)
    {
        IBrowser browser = await _browserProviderService.GetBrowserAsync();

        using IPage page = await browser.NewPageAsync();

        await page.SetContentAsync(pdfPrintData.Document.DocumentNode.OuterHtml);

        PdfOptions pdfOptions
            = GetPdfOptions(homeOfferData, pdfPrintData.MarginOptions, pdfPrintData.HeaderHtml, pdfPrintData.FooterHtml);

        await page.PdfAsync(destinationFilePath, pdfOptions);
    }

    private async Task<byte[]> ConvertHtmlToPDFAndGetDataAsync(PdfPrintData pdfPrintData, HomeOfferData homeOfferData)
    {
        IBrowser browser = await _browserProviderService.GetBrowserAsync();

        using IPage page = await browser.NewPageAsync();

        await page.SetContentAsync(pdfPrintData.Document.DocumentNode.OuterHtml);

        PdfOptions pdfOptions
            = GetPdfOptions(homeOfferData, pdfPrintData.MarginOptions, pdfPrintData.HeaderHtml, pdfPrintData.FooterHtml);

        return await page.PdfDataAsync(pdfOptions);
    }

    private async Task<Stream> ConvertHtmlToPDFAndGetStreamAsync(PdfPrintData pdfPrintData, HomeOfferData homeOfferData)
    {
        IBrowser browser = await _browserProviderService.GetBrowserAsync();

        using IPage page = await browser.NewPageAsync();

        await page.SetContentAsync(pdfPrintData.Document.DocumentNode.OuterHtml);

        PdfOptions pdfOptions
            = GetPdfOptions(homeOfferData, pdfPrintData.MarginOptions, pdfPrintData.HeaderHtml, pdfPrintData.FooterHtml);

        return await page.PdfStreamAsync(pdfOptions);
    }

    private static PdfOptions GetPdfOptions(
        HomeOfferData homeOfferData,
        MarginOptions pdfMargins,
        string headerHtml,
        string footerHtml)
    {
        return new()
        {
            Format = PaperFormat.A4,
            Scale = 1,
            HeaderTemplate = headerHtml,
            FooterTemplate = footerHtml,
            DisplayHeaderFooter = true,
            OmitBackground = false,
            PrintBackground = true,
            MarginOptions = pdfMargins
        };
    }
}
