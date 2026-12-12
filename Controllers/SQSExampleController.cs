using Microsoft.AspNetCore.Mvc;
using MVC_APU_FlowerShop2023.Models;
using Microsoft.AspNetCore.WebUtilities;
using System.Text.Json;
using Amazon;
using Amazon.SQS;
using Amazon.SQS.Model;

namespace MVC_APU_FlowerShop2023.Controllers
{
    public class SQSExampleController : Controller
    {
        private const string QueueName =
            "FlowerShopSQS-NPI000270";

        private const string apiUrl =
            "https://jjsf07tw95.execute-api.us-east-1.amazonaws.com/dev/SendMessageToSQS";

        private readonly IConfiguration _configuration;

        public SQSExampleController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private List<string> getInfo()
        {
            List<string> keys = new List<string>();

            keys.Add(_configuration["Values:Key1"]!);
            keys.Add(_configuration["Values:Key2"]!);
            keys.Add(_configuration["Values:Key3"]!);

            return keys;
        }

        private async Task getWaitingCount()
        {
            try
            {
                List<string> keys = getInfo();

                using var sqsClient = new AmazonSQSClient(
                    keys[0],
                    keys[1],
                    keys[2],
                    RegionEndpoint.USEast1
                );

                var response = await sqsClient.GetQueueUrlAsync(
                    new GetQueueUrlRequest
                    {
                        QueueName = QueueName
                    });

                var numberRequest = new GetQueueAttributesRequest
                {
                    QueueUrl = response.QueueUrl,
                    AttributeNames = new List<string>
                    {
                        "ApproximateNumberOfMessages"
                    }
                };

                var response1 = await sqsClient
                    .GetQueueAttributesAsync(numberRequest);

                ViewBag.messageCount =
                    response1.ApproximateNumberOfMessages;
            }
            catch (Exception)
            {
                ViewBag.messageCount = "Unavailable";
            }
        }

        public async Task<IActionResult> Index()
        {
            await getWaitingCount();

            return View(new reservationInfo
            {
                pax = 1,
                ReservationDate = DateTime.Today
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> sendMessage(
            reservationInfo reservation)
        {
            if (reservation.ReservationDate.Date < DateTime.Today)
            {
                ModelState.AddModelError(
                    "ReservationDate",
                    "Reservation date cannot be in the past."
                );
            }

            if (!ModelState.IsValid)
            {
                await getWaitingCount();
                return View("Index", reservation);
            }

            var parameters = new Dictionary<string, string?>
            {
                ["customer"] = reservation.customer,
                ["pax"] = reservation.pax.ToString(),
                ["reservedDate"] = DateTime.Now.ToString("yyyy-MM-dd"),
                ["reservationDate"] = reservation.ReservationDate
                    .ToString("yyyy-MM-dd")
            };

            var url = QueryHelpers.AddQueryString(
                apiUrl, parameters);

            using var httpcall = new HttpClient();

            try
            {
                var response = await httpcall.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    string responseData =
                        await response.Content.ReadAsStringAsync();

                    using var json = JsonDocument.Parse(responseData);

                    if (json.RootElement.TryGetProperty(
                        "result", out var result)
                        && result.GetString() == "Success")
                    {
                        TempData["Success"] =
                            "Reservation submitted successfully!";

                        return RedirectToAction("Index");
                    }

                    return Content(responseData, "application/json");
                }

                return BadRequest(
                    $"API Error: {response.StatusCode}");
            }
            catch (Exception)
            {
                return BadRequest(
                    "Unable to connect to the reservation API.");
            }
        }
    }
}
