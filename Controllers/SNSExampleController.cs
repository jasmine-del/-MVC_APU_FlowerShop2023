using Microsoft.AspNetCore.Mvc;
using Amazon;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations;

namespace MVC_APU_FlowerShop2023.Controllers
{
    public class SNSExampleController : Controller
    {
        private const string topicARN =
            "arn:aws:sns:us-east-1:891377099752:FlowerShopSNS-NPI000270";

        private readonly IConfiguration _configuration;

        public SNSExampleController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private List<string> getKeysInformation()
        {
            List<string> keys = new List<string>();

            keys.Add(_configuration["Values:Key1"]!);
            keys.Add(_configuration["Values:Key2"]!);
            keys.Add(_configuration["Values:Key3"]!);

            return keys;
        }

        // Function 1: Display subscription page
        public IActionResult Index()
        {
            return View();
        }

        // Function 2: Register email subscription
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> subscription(string EmailId)
        {
            if (string.IsNullOrWhiteSpace(EmailId)
                || !new EmailAddressAttribute().IsValid(EmailId))
            {
                return BadRequest("Please enter a valid email address!");
            }

            List<string> keys = getKeysInformation();

            using var snsClient =
                new AmazonSimpleNotificationServiceClient(
                    keys[0],
                    keys[1],
                    keys[2],
                    RegionEndpoint.USEast1
                );

            try
            {
                SubscribeRequest emailRequest =
                    new SubscribeRequest(topicARN, "email", EmailId);

                await snsClient.SubscribeAsync(emailRequest);

                return Content(
                    "Subscription requested! Please check your email to confirm."
                );
            }
            catch (AmazonSimpleNotificationServiceException ex)
            {
                return BadRequest("SNS Error: " + ex.ErrorCode);
            }
        }

        // Function 3: Display broadcast email page
        [Authorize(Roles = "Admin")]
        public IActionResult sendBroadcastEmail()
        {
            return View();
        }

        // Function 4: Broadcast message to subscribers
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> broadcastEmail(string broadcastText)
        {
            if (string.IsNullOrWhiteSpace(broadcastText))
            {
                return BadRequest("Please enter a message!");
            }

            List<string> keys = getKeysInformation();

            using var snsClient =
                new AmazonSimpleNotificationServiceClient(
                    keys[0],
                    keys[1],
                    keys[2],
                    RegionEndpoint.USEast1
                );

            try
            {
                PublishRequest pubRequest = new PublishRequest
                {
                    TopicArn = topicARN,
                    Message = broadcastText,
                    Subject = "Flower Shop Notification"
                };

                await snsClient.PublishAsync(pubRequest);

                return Content("Broadcast message successfully submitted!");
            }
            catch (AmazonSimpleNotificationServiceException ex)
            {
                return BadRequest("SNS Error: " + ex.ErrorCode);
            }
        }
    }
}
