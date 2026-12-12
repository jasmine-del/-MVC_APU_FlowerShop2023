using Microsoft.AspNetCore.Mvc;
using MVC_APU_FlowerShop2023.Models;
using MVC_APU_FlowerShop2023.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.IO;
using Amazon;
using Amazon.S3;
using Amazon.S3.Model;

namespace MVC_APU_FlowerShop2023.Controllers
{
    public class FlowersController : Controller
    {
        private readonly MVC_APU_FlowerShop2023Context _context;
        private readonly IConfiguration _configuration;

        private const string s3BucketName = "mvcflowershop2023-npi000270";

        public FlowersController(
            MVC_APU_FlowerShop2023Context context,
            IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        private List<string> getValues()
        {
            List<string> values = new List<string>();

            values.Add(_configuration["Values:Key1"]!);
            values.Add(_configuration["Values:Key2"]!);
            values.Add(_configuration["Values:Key3"]!);

            return values;
        }

        // Display all flowers with their images
        public async Task<IActionResult> Index()
        {
            List<Flower> flowers = await _context.FlowerTable
                .AsNoTracking()
                .ToListAsync();

            List<string> values = getValues();

            using var awsS3client = new AmazonS3Client(
                values[0],
                values[1],
                values[2],
                RegionEndpoint.USEast1
            );

            foreach (var flower in flowers)
            {
                // Support previously uploaded images
                string? imageKey = flower.FlowerS3Key;

                if (string.IsNullOrEmpty(imageKey)
                    && flower.FlowerURL?.StartsWith("images/") == true)
                {
                    imageKey = flower.FlowerURL;
                }

                if (!string.IsNullOrEmpty(imageKey))
                {
                    GetPreSignedUrlRequest request =
                        new GetPreSignedUrlRequest
                        {
                            BucketName = s3BucketName,
                            Key = imageKey,
                            Expires = DateTime.UtcNow.AddHours(1),
                            Verb = HttpVerb.GET,
                            Protocol = Protocol.HTTPS
                        };

                    flower.FlowerURL =
                        awsS3client.GetPreSignedURL(request);
                }
            }

            return View(flowers);
        }

        // Load Add Flower page
        public IActionResult AddData()
        {
            return View();
        }

        // Add flower and upload image to S3
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddData(
            Flower flower, IFormFile? imagefile)
        {
            if (ModelState.IsValid)
            {
                flower.FlowerURL = null;
                flower.FlowerS3Key = null;

                if (imagefile != null)
                {
                    if (imagefile.Length <= 0)
                    {
                        return BadRequest("The selected image is empty!");
                    }

                    if (imagefile.Length > 1048576)
                    {
                        return BadRequest("Image size must not exceed 1MB!");
                    }

                    if (imagefile.ContentType.ToLower() != "image/png"
                        && imagefile.ContentType.ToLower() != "image/jpeg"
                        && imagefile.ContentType.ToLower() != "image/gif")
                    {
                        return BadRequest("Invalid image type!");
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
                        string fileName = "images/" + Guid.NewGuid()
                            + "_" + Path.GetFileName(imagefile.FileName);

                        using var stream = imagefile.OpenReadStream();

                        PutObjectRequest uploadRequest = new PutObjectRequest
                        {
                            BucketName = s3BucketName,
                            Key = fileName,
                            InputStream = stream,
                            ContentType = imagefile.ContentType
                        };

                        await awsS3client.PutObjectAsync(uploadRequest);

                        flower.FlowerS3Key = fileName;
                    }
                    catch (AmazonS3Exception ex)
                    {
                        return BadRequest("S3 Upload Error: " + ex.ErrorCode);
                    }
                }

                _context.Add(flower);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            return View(flower);
        }

        // Load an update page for the user
        public async Task<IActionResult> EditData(int? FlowerID)
        {
            if (FlowerID == null)
            {
                return NotFound();
            }

            var flower = await _context.FlowerTable.FindAsync(FlowerID);

            if (flower == null)
            {
                return BadRequest(FlowerID + " is not found in the table!");
            }

            return View(flower);
        }

        // Update flower details
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.Authorization.Authorize]
        public async Task<IActionResult> UpdateData(
            Flower flower, IFormFile? imagefile)
        {
            if (!ModelState.IsValid)
            {
                return View("EditData", flower);
            }

            var existingFlower = await _context.FlowerTable
                .FindAsync(flower.FlowerID);

            if (existingFlower == null)
            {
                return NotFound();
            }

            string? oldImageKey = existingFlower.FlowerS3Key;

            if (string.IsNullOrEmpty(oldImageKey)
                && existingFlower.FlowerURL?.StartsWith("images/") == true)
            {
                oldImageKey = existingFlower.FlowerURL;
            }

            existingFlower.FlowerName = flower.FlowerName;
            existingFlower.FlowerType = flower.FlowerType;
            existingFlower.FlowerProducedDate = flower.FlowerProducedDate;
            existingFlower.FlowerPrice = flower.FlowerPrice;

            // Update details without replacing the image
            if (imagefile == null)
            {
                await _context.SaveChangesAsync();
                return RedirectToAction("Index", "Flowers");
            }

            // Validate the new image
            if (imagefile.Length <= 0)
            {
                return BadRequest("The selected image is empty!");
            }

            if (imagefile.Length > 1048576)
            {
                return BadRequest("Image size must not exceed 1MB!");
            }

            if (imagefile.ContentType.ToLower() != "image/png"
                && imagefile.ContentType.ToLower() != "image/jpeg"
                && imagefile.ContentType.ToLower() != "image/gif")
            {
                return BadRequest("Invalid image type!");
            }

            List<string> values = getValues();

            using var awsS3client = new AmazonS3Client(
                values[0],
                values[1],
                values[2],
                RegionEndpoint.USEast1
            );

            string newImageKey = "images/" + Guid.NewGuid()
                + "_" + Path.GetFileName(imagefile.FileName);

            try
            {
                // Upload the new image
                using var stream = imagefile.OpenReadStream();

                PutObjectRequest uploadRequest = new PutObjectRequest
                {
                    BucketName = s3BucketName,
                    Key = newImageKey,
                    InputStream = stream,
                    ContentType = imagefile.ContentType
                };

                await awsS3client.PutObjectAsync(uploadRequest);
            }
            catch (AmazonS3Exception ex)
            {
                return BadRequest("S3 Upload Error: " + ex.ErrorCode);
            }

            // Update the database reference
            existingFlower.FlowerS3Key = newImageKey;
            existingFlower.FlowerURL = null;

            await _context.SaveChangesAsync();

            // Delete the previous image after saving successfully
            if (!string.IsNullOrEmpty(oldImageKey)
                && oldImageKey.StartsWith("images/"))
            {
                try
                {
                    DeleteObjectRequest deleteRequest = new DeleteObjectRequest
                    {
                        BucketName = s3BucketName,
                        Key = oldImageKey
                    };

                    await awsS3client.DeleteObjectAsync(deleteRequest);
                }
                catch (AmazonS3Exception)
                {
                    TempData["Warning"] =
                        "Flower updated, but the old image could not be deleted.";
                }
            }

            return RedirectToAction("Index", "Flowers");
        }

        // Delete flower record
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.Authorization.Authorize]
        public async Task<IActionResult> DeleteData(int? FlowerID)
        {
            if (FlowerID == null)
            {
                return NotFound();
            }

            var flower = await _context.FlowerTable.FindAsync(FlowerID);

            if (flower == null)
            {
                return BadRequest(FlowerID + " is not found in the list!");
            }

            string? imageKey = flower.FlowerS3Key;

            // Support previously uploaded images
            if (string.IsNullOrEmpty(imageKey)
                && flower.FlowerURL?.StartsWith("images/") == true)
            {
                imageKey = flower.FlowerURL;
            }

            try
            {
                if (!string.IsNullOrEmpty(imageKey))
                {
                    List<string> values = getValues();

                    using var awsS3client = new AmazonS3Client(
                        values[0],
                        values[1],
                        values[2],
                        RegionEndpoint.USEast1
                    );

                    DeleteObjectRequest deleteRequest = new DeleteObjectRequest
                    {
                        BucketName = s3BucketName,
                        Key = imageKey
                    };

                    await awsS3client.DeleteObjectAsync(deleteRequest);
                }

                _context.FlowerTable.Remove(flower);
                await _context.SaveChangesAsync();

                return RedirectToAction("Index", "Flowers");
            }
            catch (AmazonS3Exception ex)
            {
                return BadRequest("S3 Delete Error: " + ex.ErrorCode);
            }
        }
    }
}