using System.Net;
using System.Net.Http.Json;
using DojoMaster.Domain.Entities;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Academies;

public sealed class BrandingTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public BrandingTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetPublicBranding_ReturnsAcademyVisualIdentity_BySlug()
    {
        var academyId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Academies.Add(new Academy
            {
                Id = academyId,
                Name = "CT Michael Queixo JJ",
                Slug = "michael-queixo-jj",
                AddressDisplay = "Rua das Artes Marciais, 123 - São Paulo/SP",
                LogoUrl = "https://cdn.dojomaster.local/logo.png",
                IconUrl = "https://cdn.dojomaster.local/icon.png",
                WatermarkUrl = "https://cdn.dojomaster.local/watermark.png",
                BannerUrl = "https://cdn.dojomaster.local/banner.png",
                PrimaryColor = "#B91C1C",
                SecondaryColor = "#1E293B"
            });
            await db.SaveChangesAsync();
        }

        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/public/academies/michael-queixo-jj/branding");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<AcademyBrandingDto>();
        Assert.NotNull(dto);
        Assert.Equal(academyId, dto.Id);
        Assert.Equal("CT Michael Queixo JJ", dto.Name);
        Assert.Equal("michael-queixo-jj", dto.Slug);
        Assert.Equal("Rua das Artes Marciais, 123 - São Paulo/SP", dto.AddressDisplay);
        Assert.Equal("https://cdn.dojomaster.local/logo.png", dto.LogoUrl);
        Assert.Equal("https://cdn.dojomaster.local/icon.png", dto.IconUrl);
        Assert.Equal("https://cdn.dojomaster.local/watermark.png", dto.WatermarkUrl);
        Assert.Equal("https://cdn.dojomaster.local/banner.png", dto.BannerUrl);
        Assert.Equal("#B91C1C", dto.PrimaryColor);
        Assert.Equal("#1E293B", dto.SecondaryColor);
    }

    [Fact]
    public async Task GetPublicBranding_Returns404WithErrorCode_WhenSlugUnknown()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/public/academies/does-not-exist/branding");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("ACADEMY_NOT_FOUND", error.ErrorCode);
    }
}
