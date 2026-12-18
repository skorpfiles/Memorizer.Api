using AutoMapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SkorpFiles.Memorizer.Api.Models.Interfaces.BusinessLogic;
using SkorpFiles.Memorizer.Api.Models.Utils;
using SkorpFiles.Memorizer.Api.Web.Controllers.Abstract;
using SkorpFiles.Memorizer.Api.Web.Exceptions;
using SkorpFiles.Memorizer.Api.Web.Models.ApiEntities;
using SkorpFiles.Memorizer.Api.Web.Models.Requests.Images;
using SkorpFiles.Memorizer.Api.Web.Models.Responses.Images;

namespace SkorpFiles.Memorizer.Api.Web.Controllers
{
    /// <summary>
    /// Images for Markdown question texts and untyped answers, where they are written as <c>![alt](img:{imageId})</c>.
    /// Used both when editing questions (Repository) and in trainings (Training).
    /// </summary>
    [ApiController]
    [Route("[controller]")]
    public class ImagesController(IImagesLogic imagesLogic, UserManager<DataAccess.Models.ApplicationUser> userManager,
        IUserStore<DataAccess.Models.ApplicationUser> userStore, IMapper mapper) : ControllerWithUserInfo(userManager, userStore)
    {
        // Room for the multipart boundaries and part headers around the file.
        private const int UploadRequestOverheadBytes = 64 * 1024;

        /// <summary>
        /// Uploads an image: JPEG, PNG, GIF or WebP, up to 5 MB, sent as multipart/form-data in the "file" field.
        /// Returns the new image's ID and a link to it.
        /// </summary>
        [HttpPut]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(Restrictions.ImageMaxSizeBytes + UploadRequestOverheadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = Restrictions.ImageMaxSizeBytes + UploadRequestOverheadBytes)]
        public async Task<IActionResult> UploadImageAsync(IFormFile? file)
        {
            return await ExecuteActionToBusinessLogicAsync(async () =>
            {
                if (file == null)
                    throw new BadRequestException("The image file is missing: send it in the \"file\" field of a multipart/form-data request.");

                var userGuid = await GetCurrentUserGuidAsync();
                await using var content = file.OpenReadStream();
                var result = await imagesLogic.UploadImageAsync(userGuid, content, HttpContext.RequestAborted);
                return Ok(mapper.Map<ImageLink>(result));
            });
        }

        /// <summary>
        /// Returns links to the images the user may see: their own uploads, and images of questions in public
        /// questionnaires or in the user's own questionnaires. Unknown and inaccessible IDs are left out.
        /// </summary>
        // POST rather than GET: the IDs travel in the body, like in Repository/Questionnaires/QuestionsCounts.
        [Route("Links")]
        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> GetImageLinksAsync(GetImageLinksRequest request)
        {
            return await ExecuteActionToBusinessLogicAsync(async () =>
            {
                var userGuid = await GetCurrentUserGuidAsync();
                var result = await imagesLogic.GetImageLinksAsync(userGuid, request.ImageIds ?? [], HttpContext.RequestAborted);
                return Ok(new GetImageLinksResponse { Images = mapper.Map<List<ImageLink>>(result) });
            });
        }
    }
}
