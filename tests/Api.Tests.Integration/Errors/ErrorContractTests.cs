using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Tests.Common;
using Xunit;

namespace Api.Tests.Integration.Errors;

public class ErrorContractTests(IntegrationTestWebFactory factory) : BaseIntegrationTest(factory)
{
    [Fact]
    public async Task ShouldReturnProblemDetailsForUnknownRoute()
    {
        // Act
        var response = await Client.GetAsync("this-route-does-not-exist");

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be((int)HttpStatusCode.NotFound);
        problem.Extensions.Should().ContainKey("traceId");
    }

    [Fact]
    public async Task ShouldReturnProblemDetailsForUnsupportedMethod()
    {
        // Act
        var response = await Client.PatchAsync("categories", content: null);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be((int)HttpStatusCode.MethodNotAllowed);
    }

    [Theory]
    [InlineData("categories/00000000-0000-0000-0000-000000000000", "id")]
    [InlineData("products/00000000-0000-0000-0000-000000000000", "id")]
    [InlineData("products/00000000-0000-0000-0000-000000000000/images", "productId")]
    [InlineData("products/3f2a8c1e-0d4b-4c6e-9a7f-5b1d2e3c4a5f/images/00000000-0000-0000-0000-000000000000", "imageId")]
    [InlineData("products/00000000-0000-0000-0000-000000000000/reviews", "productId")]
    [InlineData("products/3f2a8c1e-0d4b-4c6e-9a7f-5b1d2e3c4a5f/reviews/00000000-0000-0000-0000-000000000000", "reviewId")]
    public async Task ShouldReturnValidationProblemDetailsForEmptyIdInRoute(string route, string parameterName)
    {
        // Act
        var response = await Client.GetAsync(route);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKey(parameterName);
    }

    [Fact]
    public async Task ShouldReturnValidationProblemDetailsForMalformedJson()
    {
        // Arrange
        using var content = new StringContent("{ \"name\": ", Encoding.UTF8, "application/json");

        // Act
        var response = await Client.PostAsync("categories", content);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be((int)HttpStatusCode.BadRequest);
    }
}
