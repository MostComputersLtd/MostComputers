using FluentValidation;
using MOSTComputers.Services.ProductRegister.Models.Requests.PromotionFile;
using static MOSTComputers.Services.ProductRegister.Validation.CommonValueConstraints.PromotionFileInfoConstraints;

namespace MOSTComputers.Services.ProductRegister.Validation.PromotionFileInfo;
internal sealed class CreatePromotionFileRequestValidator : AbstractValidator<CreatePromotionFileRequest>
{
    public CreatePromotionFileRequestValidator()
    {
        RuleFor(x => x.Name).NotEmptyOrWhiteSpace().MaximumLength(NameMaxLength);

        RuleFor(x => x.ValidTo)
            .GreaterThan(x => x.ValidFrom)
            .When(x => x.ValidFrom != null && x.ValidTo != null);

        RuleFor(x => x.FileExtension).NotNullOrWhiteSpace().MaximumLength(FileExtensionMaxLength);
        RuleFor(x => x.FileData).NotNull().NotEmpty();
        RuleFor(x => x.ContentType).NotNullOrWhiteSpace().MaximumLength(ContentTypeMaxLength);
        RuleFor(x => x.Description).NotEmptyOrWhiteSpace().MaximumLength(DescriptionMaxLength);
        RuleFor(x => x.RelatedProductsString).NotEmptyOrWhiteSpace().MaximumLength(RelatedProductsStringMaxLength);
        RuleFor(x => x.CreateUserName).NotNullOrWhiteSpace().MaximumLength(CreateUserNameMaxLength);
    }
}
