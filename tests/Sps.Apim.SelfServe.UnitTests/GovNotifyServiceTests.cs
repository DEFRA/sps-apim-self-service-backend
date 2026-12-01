using Microsoft.Extensions.Options;
using Sps.Apim.SelfServe.Infrastructure.Notifications;
using Xunit;

namespace Sps.Apim.SelfServe.UnitTests;

public sealed class GovNotifyServiceTests
{
    [Theory]
    [InlineData("", "activation-template")]
    [InlineData("api-key", "")]
    public async Task SendActivationEmail_requires_notify_configuration(
        string apiKey,
        string activationTemplateId)
    {
        var service = new GovNotifyService(
            Options.Create(new GovNotifyOptions
            {
                ApiKey = apiKey,
                ActivationTemplateId = activationTemplateId
            }));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SendActivationEmailAsync(
                "requester@example.gov.uk",
                "https://portal.example.gov.uk/activate",
                CancellationToken.None));

        Assert.Contains(
            string.IsNullOrWhiteSpace(apiKey) ? "GovNotify:ApiKey" : "GovNotify:ActivationTemplateId",
            exception.Message);
    }
}
