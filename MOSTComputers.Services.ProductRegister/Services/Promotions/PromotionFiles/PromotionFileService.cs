using FluentValidation;
using FluentValidation.Results;
using OneOf;
using OneOf.Types;
using MOSTComputers.Models.FileManagement.Models;
using MOSTComputers.Models.Product.Models.Validation;
using MOSTComputers.Services.ProductRegister.Models.Requests.PromotionFile;
using MOSTComputers.Services.ProductRegister.Models.Responses;
using MOSTComputers.Services.ProductRegister.Services.Contracts;
using MOSTComputers.Services.PromotionFileManagement.Services.Contracts;
using MOSTComputers.Utils.OneOf;

using static MOSTComputers.Services.ProductRegister.Utils.ValidationUtils;
using MOSTComputers.Models.Product.Models.Promotions.Files;
using MOSTComputers.Services.DataAccess.Products.DataAccess.Promotions.Files.Contracts;
using MOSTComputers.Services.DataAccess.Products.Models.Requests.Promotions.Files.PromotionFiles;
using MOSTComputers.Services.ProductRegister.Services.Promotions.PromotionFiles.Contracts;
using MOSTComputers.Services.PromotionFileManagement.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MOSTComputers.Services.DataAccess.Products.Models.Responses.Promotions.PromotionFileInfos;

namespace MOSTComputers.Services.ProductRegister.Services.Promotions.PromotionFiles;
internal sealed class PromotionFileService : IPromotionFileService
{
    public PromotionFileService(
        IPromotionFileInfoRepository promotionFileInfoService,
        IPromotionProductFileInfoRepository promotionProductFileInfoRepository,
        [FromKeyedServices(ConfigureServices.PromotionFileManagerKey)] ILocalFileManagementService promotionFileManagementService,
        ITransactionExecuteService transactionExecuteService,
        IValidator<CreatePromotionFileRequest>? createRequestValidator = null,
        IValidator<UpdatePromotionFileRequest>? updateRequestValidator = null)
    {
        _promotionFileInfoRepository = promotionFileInfoService;
        _promotionProductFileInfoRepository = promotionProductFileInfoRepository;
        _promotionFileManagementService = promotionFileManagementService;
        _transactionExecuteService = transactionExecuteService;

        _createRequestValidator = createRequestValidator;
        _updateRequestValidator = updateRequestValidator;
    }

    private const string _idDoesNotExistErrorMessage = "Id does not correspond to any known promotion file id";

    private readonly IPromotionFileInfoRepository _promotionFileInfoRepository;
    private readonly IPromotionProductFileInfoRepository _promotionProductFileInfoRepository;
    private readonly ILocalFileManagementService _promotionFileManagementService;
    private readonly ITransactionExecuteService _transactionExecuteService;

    private readonly IValidator<CreatePromotionFileRequest>? _createRequestValidator;
    private readonly IValidator<UpdatePromotionFileRequest>? _updateRequestValidator;

    public async Task<List<PromotionFileInfo>> GetAllAsync()
    {
        return await _promotionFileInfoRepository.GetAllAsync();
    }

    public async Task<List<PromotionFileInfo>> GetAllByActivityAsync(bool active = true)
    {
        return await _promotionFileInfoRepository.GetAllByActivityAsync(active);
    }

    public async Task<PromotionFileInfo?> GetByIdAsync(int id)
    {
        return await _promotionFileInfoRepository.GetByIdAsync(id);
    }

    public async Task<Stream?> GetFileDataByIdAsync(int fileInfoId)
    {
        PromotionFileInfo? fileInfo = await _promotionFileInfoRepository.GetByIdAsync(fileInfoId);

        if (fileInfo is null)
        {
            return null;
        }

        return _promotionFileManagementService.GetFileStream(fileInfo.FileName);
    }

    public async Task<List<PromotionFileInfo>> GetByIdsAsync(IEnumerable<int> ids)
    {
        if (!ids.Any()) return [];

        return await _promotionFileInfoRepository.GetByIdsAsync(ids);
    }

    public async Task<OneOf<int, ValidationResult, FileAlreadyExistsResult, UnexpectedFailureResult>> InsertAsync(
        CreatePromotionFileRequest createRequest)
    {
        ValidationResult validationResult = ValidateDefault(_createRequestValidator, createRequest);

        if (!validationResult.IsValid) return validationResult;

        OneOf<int, FileAlreadyExistsResult, UnexpectedFailureResult> insertResult
            = await _transactionExecuteService.ExecuteActionInTransactionAndCommitWithConditionAsync(
                InsertInternalAsync,
                result => result.Match(
                    id => true,
                    fileAlreadyExistsResult => false,
                    unexpectedFailureResult => false),
                createRequest);

        return insertResult.Map<int, ValidationResult, FileAlreadyExistsResult, UnexpectedFailureResult>();
    }

    private async Task<OneOf<int, FileAlreadyExistsResult, UnexpectedFailureResult>> InsertInternalAsync(
        CreatePromotionFileRequest createRequest)
    {
        DateTime createDate = DateTime.Now;

        string fileExtension = createRequest.FileExtension;

        if (fileExtension.StartsWith('.'))
        {
            fileExtension = fileExtension[1..];
        }

        PromotionFileInfoCreateRequest promotionFileInfoCreateRequest = new()
        {
            Name = createRequest.Name,
            Active = createRequest.Active,
            FileExtension = fileExtension,
            ContentType = createRequest.ContentType,
            ValidFrom = createRequest.ValidFrom,
            ValidTo = createRequest.ValidTo,
            Description = createRequest.Description,
            RelatedProductsString = createRequest.RelatedProductsString,
            CreateUserName = createRequest.CreateUserName,
            CreateDate = createDate,
            LastUpdateUserName = createRequest.CreateUserName,
            LastUpdateDate = createDate
        };

        OneOf<PromotionFileInfoInsertResponse, UnexpectedFailureResult> createPromotionFileInfoResult
            = await _promotionFileInfoRepository.InsertAsync(promotionFileInfoCreateRequest);

        return await createPromotionFileInfoResult.MatchAsync(
            async response =>
            {
                OneOf<Success, FileAlreadyExistsResult> addFileResult
                    = await _promotionFileManagementService.AddFileAsync(response.FileName, createRequest.FileData);

                return addFileResult.Match<OneOf<int, FileAlreadyExistsResult, UnexpectedFailureResult>>(
                    success => response.Id,
                    fileAlreadyExistsResult => fileAlreadyExistsResult);
            },
            unexpectedFailureResult => unexpectedFailureResult);
    }

    public async Task<OneOf<Success, NotFound, ValidationResult, FileDoesntExistResult, FileAlreadyExistsResult>> UpdateAsync(
        UpdatePromotionFileRequest updateRequest)
    {
        ValidationResult validationResult = ValidateDefault(_updateRequestValidator, updateRequest);

        if (!validationResult.IsValid) return validationResult;

        return await _transactionExecuteService.ExecuteActionInTransactionAndCommitWithConditionAsync(
            UpdateInternalAsync,
            result => result.Match(
                id => true,
                validationResult => false,
                fileDoesntExistResult => false,
                fileAlreadyExistsResult => false,
                unexpectedFailureResult => false),
            updateRequest);
    }

    private async Task<OneOf<Success, NotFound, ValidationResult, FileDoesntExistResult, FileAlreadyExistsResult>> UpdateInternalAsync(
        UpdatePromotionFileRequest updateRequest)
    {
        PromotionFileInfo? currentPromotionFileInfo = await _promotionFileInfoRepository.GetByIdAsync(updateRequest.Id);

        if (currentPromotionFileInfo is null)
        {
            ValidationResult invalidIdValidationResult = new();

            ValidationFailure invalidIdValidationFailure = new(
                nameof(UpdatePromotionFileRequest.Id), _idDoesNotExistErrorMessage);

            invalidIdValidationResult.Errors.Add(invalidIdValidationFailure);

            return invalidIdValidationResult;
        }

        string currentFileExtension = Path.GetExtension(currentPromotionFileInfo.FileName);

        currentFileExtension = currentFileExtension[1..];

        string newFileExtension = currentFileExtension;
        string newContentType = currentPromotionFileInfo.ContentType;

        if (updateRequest.NewFileData != null)
        {
            newFileExtension = updateRequest.NewFileData.FileExtension;
            newContentType = updateRequest.NewFileData.ContentType;
        }

        if (newFileExtension.StartsWith('.'))
        {
            newFileExtension = newFileExtension[1..];
        }

        DateTime updateDate = DateTime.Now;

        PromotionFileInfoUpdateRequest promotionFileInfoUpdateRequest = new()
        {
            Id = updateRequest.Id,
            Name = updateRequest.Name,
            Active = updateRequest.Active,
            FileExtension = newFileExtension,
            ContentType = newContentType,
            ValidFrom = updateRequest.ValidFrom,
            ValidTo = updateRequest.ValidTo,
            Description = updateRequest.Description,
            RelatedProductsString = updateRequest.RelatedProductsString,
            LastUpdateUserName = updateRequest.UpdateUserName,
            LastUpdateDate = updateDate,
        };

        OneOf<string, NotFound> updatePromotionFileInfoResult
            = await _promotionFileInfoRepository.UpdateAsync(promotionFileInfoUpdateRequest);

        return await updatePromotionFileInfoResult.MatchAsync(
            async newFileName =>
            {
                if (updateRequest.NewFileData is null) return new Success();

                PromotionFileData newFileData = updateRequest.NewFileData;

                if (currentFileExtension == newFileExtension
                    && currentPromotionFileInfo.ContentType == newFileData.ContentType)
                {
                    OneOf<Success, FileDoesntExistResult> updateFileResult = await _promotionFileManagementService.UpdateFileAsync(
                        currentPromotionFileInfo.FileName, updateRequest.NewFileData.Data);

                    return updateFileResult.Map<Success, NotFound, ValidationResult, FileDoesntExistResult, FileAlreadyExistsResult>();
                }

                OneOf<Success, FileDoesntExistResult> deleteFileResult
                    = _promotionFileManagementService.DeleteFile(currentPromotionFileInfo.FileName);

                if (!deleteFileResult.IsT0)
                {
                    return deleteFileResult.Map<Success, NotFound, ValidationResult, FileDoesntExistResult, FileAlreadyExistsResult>();
                }

                OneOf<Success, FileAlreadyExistsResult> addNewFileResult
                    = await _promotionFileManagementService.AddFileAsync(newFileName, updateRequest.NewFileData.Data);

                return addNewFileResult.Map<Success, NotFound, ValidationResult, FileDoesntExistResult, FileAlreadyExistsResult>();
            },
            notFound => notFound);
    }

    public async Task<OneOf<Success, NotFound, PromotionFileHasRelationsResult, FileDoesntExistResult>> DeleteAsync(
        int promotionFileInfoId)
    {
        return await _transactionExecuteService.ExecuteActionInTransactionAndCommitWithConditionAsync(
            DeleteInternalAsync,
            result => result.Match(
                success => true,
                notFound => false,
                promotionFileHasRelationsResult => false,
                fileDoesntExistResult => false),
            promotionFileInfoId);
    }

    private async Task<OneOf<Success, NotFound, PromotionFileHasRelationsResult, FileDoesntExistResult>> DeleteInternalAsync(int promotionFileInfoId)
    {
        PromotionFileInfo? promotionFileInfoToDelete = await _promotionFileInfoRepository.GetByIdAsync(promotionFileInfoId);

        if (promotionFileInfoToDelete is null) return new NotFound();

        bool doesPromotionFileHaveRelatedProducts
            = await _promotionProductFileInfoRepository.DoesExistForPromotionFileAsync(promotionFileInfoId);

        if (doesPromotionFileHaveRelatedProducts)
        {
            return new PromotionFileHasRelationsResult()
            {
                PromotionFileId = promotionFileInfoId,
            };
        }

        bool deletePromotionFileInfoResult = await _promotionFileInfoRepository.DeleteAsync(promotionFileInfoId);

        if (!deletePromotionFileInfoResult) return new NotFound();

        OneOf<Success, FileDoesntExistResult> deleteFileResult
            = _promotionFileManagementService.DeleteFile(promotionFileInfoToDelete.FileName);

        return deleteFileResult.Map<Success, NotFound, PromotionFileHasRelationsResult, FileDoesntExistResult>();
    }
}
