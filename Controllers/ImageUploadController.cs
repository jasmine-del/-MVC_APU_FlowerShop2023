using Microsoft.AspNetCore.Mvc;
using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Configuration;
using System.IO;
using Microsoft.AspNetCore.Http;
using MVC_APU_FlowerShop2023.Models;
using MVC_APU_FlowerShop2023.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace MVC_APU_FlowerShop2023.Controllers
{
    public class ImageUploadController : Controller
    {
        private const string s3BucketName = "mvcflowershop2023-npi000270";

        private readonly IConfiguration _configuration;
        private readonly MVC_APU_FlowerShop2023Context _context;

        public ImageUploadController(
            IConfiguration configuration,
            MVC_APU_FlowerShop2023Context context)
        {
            _configuration = configuration;
            _context = context;
        }

        private List<string> getValues()
        {
            List<string> values = new List<string>();

            values.Add(_configuration["Values:Key1"]!);
            values.Add(_configuration["Values:Key2"]!);
            values.Add(_configuration["Values:Key3"]!);

            return values;
        }

        // Function 1: Display image upload page
        public IActionResult Index()
        {
            return View();
        }

        // Function 2: Upload images to S3
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessUploadImage(
            List<IFormFile> imagefile)
        {
            List<string> values = getValues();

            using var awsS3client = new AmazonS3Client(
                values[0],
                values[1],
                values[2],
                RegionEndpoint.USEast1
            );

            if (imagefile == null || imagefile.Count == 0)
            {
                return BadRequest("Please select an image.");
            }

            foreach (var image in imagefile)
            {
                if (image.Length <= 0)
                {
                    return BadRequest("The selected image is empty!");
                }

                if (image.Length > 1048576)
                {
                    return BadRequest("Image size must not exceed 1MB!");
                }

                if (image.ContentType.ToLower() != "image/png"
                    && image.ContentType.ToLower() != "image/jpeg"
                    && image.ContentType.ToLower() != "image/gif")
                {
                    return BadRequest("Invalid image type!");
                }

                try
                {
                    using var stream = image.OpenReadStream();

                    PutObjectRequest uploadRequest = new PutObjectRequest
                    {
                        InputStream = stream,
                        BucketName = s3BucketName,
                        Key = "images/" + Guid.NewGuid()
                            + "_" + Path.GetFileName(image.FileName),
                        ContentType = image.ContentType
                    };

                    await awsS3client.PutObjectAsync(uploadRequest);
                }
                catch (AmazonS3Exception ex)
                {
                    return BadRequest("S3 Upload Error: " + ex.ErrorCode);
                }
            }

            return RedirectToAction("Index", "ImageUpload");
        }

        // Function 3: Display images from S3 as a gallery
        public async Task<IActionResult> DisplayImageFromS3()
        {
            List<string> values = getValues();

            using var awsS3client = new AmazonS3Client(
                values[0],
                values[1],
                values[2],
                RegionEndpoint.USEast1
            );

            List<GalleryImage> images = new List<GalleryImage>();

            try
            {
                string? token = null;

                do
                {
                    ListObjectsV2Request request = new ListObjectsV2Request
                    {
                        BucketName = s3BucketName,
                        Prefix = "images/",
                        ContinuationToken = token
                    };

                    ListObjectsV2Response response =
                        await awsS3client.ListObjectsV2Async(request);

                    foreach (var image in response.S3Objects)
                    {
                        if (image.Key.EndsWith("/"))
                        {
                            continue;
                        }

                        GetPreSignedUrlRequest urlRequest =
                            new GetPreSignedUrlRequest
                            {
                                BucketName = s3BucketName,
                                Key = image.Key,
                                Expires = DateTime.UtcNow.AddHours(1),
                                Verb = HttpVerb.GET,
                                Protocol = Protocol.HTTPS
                            };

                        images.Add(new GalleryImage
                        {
                            ImageKey = image.Key,
                            ImageURL = awsS3client.GetPreSignedURL(urlRequest)
                        });
                    }

                    token = response.NextContinuationToken;

                } while (token != null);
            }
            catch (AmazonS3Exception ex)
            {
                return BadRequest("S3 Error: " + ex.ErrorCode);
            }

            return View(images);
        }

        // Function 4: Delete image from S3
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> DeleteImage(string ImageName)
        {
            if (string.IsNullOrWhiteSpace(ImageName)
                || !ImageName.StartsWith("images/")
                || ImageName.EndsWith("/"))
            {
                return BadRequest("Invalid image name!");
            }

            // Check whether the image is linked to a flower
            bool isImageUsed = await _context.FlowerTable.AnyAsync(
                flower => flower.FlowerS3Key == ImageName
                || flower.FlowerURL == ImageName
            );

            if (isImageUsed)
            {
                return BadRequest(
                    "Cannot delete this image because it is linked to a flower record."
                );
            }

            List<string> values = getValues();

            using var awsS3client = new AmazonS3Client(
                values[0],
                values[1],
                values[2],
                RegionEndpoint.USEast1
            );

            try
            {
                DeleteObjectRequest deleteRequest = new DeleteObjectRequest
                {
                    BucketName = s3BucketName,
                    Key = ImageName
                };

                await awsS3client.DeleteObjectAsync(deleteRequest);
            }
            catch (AmazonS3Exception ex)
            {
                return BadRequest("S3 Delete Error: " + ex.ErrorCode);
            }

            return RedirectToAction("DisplayImageFromS3", "ImageUpload");
        }

        // Function 5: Download image from S3
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> DownloadImage(string ImageName)
        {
            if (string.IsNullOrWhiteSpace(ImageName)
                || !ImageName.StartsWith("images/")
                || ImageName.EndsWith("/"))
            {
                return BadRequest("Invalid image name!");
            }

            List<string> values = getValues();

            using var awsS3client = new AmazonS3Client(
                values[0],
                values[1],
                values[2],
                RegionEndpoint.USEast1
            );

            try
            {
                GetObjectRequest request = new GetObjectRequest
                {
                    BucketName = s3BucketName,
                    Key = ImageName
                };

                using var response =
                    await awsS3client.GetObjectAsync(request);

                using var imageStream = new MemoryStream();

                await response.ResponseStream.CopyToAsync(imageStream);

                return File(
                    imageStream.ToArray(),
                    response.Headers.ContentType ?? "application/octet-stream",
                    Path.GetFileName(ImageName)
                );
            }
            catch (AmazonS3Exception ex)
            {
                return BadRequest("S3 Download Error: " + ex.ErrorCode);
            }
        }

        // Function 6: Get Pre-signed URL
        [HttpGet]
        [Authorize]
        public IActionResult GetPreSignedURLImage(string ImageName)
        {
            if (string.IsNullOrWhiteSpace(ImageName)
                || !ImageName.StartsWith("images/")
                || ImageName.EndsWith("/"))
            {
                return BadRequest("Invalid image name!");
            }

            List<string> values = getValues();

            using var awsS3client = new AmazonS3Client(
                values[0],
                values[1],
                values[2],
                RegionEndpoint.USEast1
            );

            try
            {
                GetPreSignedUrlRequest presignedrequest =
                    new GetPreSignedUrlRequest
                    {
                        BucketName = s3BucketName,
                        Key = ImageName,
                        Expires = DateTime.UtcNow.AddMinutes(1),
                        Verb = HttpVerb.GET,
                        Protocol = Protocol.HTTPS
                    };

                ViewBag.presigned =
                    awsS3client.GetPreSignedURL(presignedrequest);
            }
            catch (AmazonS3Exception ex)
            {
                return BadRequest("S3 Error: " + ex.ErrorCode);
            }

            return View();
        }
    }
}