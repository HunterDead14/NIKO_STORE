using System.Net;
using System.Net.Http.Json;
using Api.Dtos;
using Domain.Categories;
using Domain.Products;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Categories;
using Tests.Data.ProductReviews;
using Tests.Data.Products;
using Xunit;

namespace Api.Tests.Integration.ProductReviews;

public class ProductReviewsControllerTests : BaseIntegrationTest, IAsyncLifetime
{
    private readonly Category _firstTestCategory;
    private readonly Product _firstTestProduct;
    private readonly Product _secondTestProduct;

    private ProductReview _firstTestReview = null!;
    private ProductReview _secondTestReview = null!;
    private ProductReview _thirdTestReview = null!;

    private readonly string _firstProductReviewsRoute;
    private readonly string _secondProductReviewsRoute;

    public ProductReviewsControllerTests(IntegrationTestWebFactory factory) : base(factory)
    {
        _firstTestCategory = CategoriesTestData.FirstTestCategory();
        _firstTestProduct = ProductsTestData.FirstTestProduct(_firstTestCategory);
        _secondTestProduct = ProductsTestData.SecondTestProduct(_firstTestCategory);

        _firstProductReviewsRoute = $"products/{_firstTestProduct.Id}/reviews";
        _secondProductReviewsRoute = $"products/{_secondTestProduct.Id}/reviews";
    }

    [Fact]
    public async Task ShouldCreateReview()
    {
        // Arrange
        var request = new CreateProductReviewDto("Petro", 4, "Plays well right out of the box");

        // Act
        var response = await Client.PostAsJsonAsync(_firstProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var responseDto = await response.Content.ReadFromJsonAsync<ProductReviewDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.ProductId.Should().Be(_firstTestProduct.Id.Value);
        responseDto.AuthorName.Should().Be(request.AuthorName);
        responseDto.Rating.Should().Be(request.Rating);
        responseDto.Comment.Should().Be(request.Comment);
        responseDto.UpdatedAt.Should().BeNull();
        response.Headers.Location!.ToString().Should().Contain($"{_firstProductReviewsRoute}/{responseDto.Id}");

        var dbReview = await Context.ProductReviews.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == new ProductReviewId(responseDto.Id));
        dbReview.Should().NotBeNull();
        dbReview!.ProductId.Should().Be(_firstTestProduct.Id);
        dbReview.AuthorName.Should().Be(request.AuthorName);
        dbReview.Rating.Should().Be(request.Rating);
        dbReview.Comment.Should().Be(request.Comment);
    }

    [Fact]
    public async Task ShouldCreateReviewBySameAuthorForAnotherProduct()
    {
        // Arrange
        var request = new CreateProductReviewDto(_firstTestReview.AuthorName, 2, "Not my kind of neck profile");

        // Act
        var response = await Client.PostAsJsonAsync(_secondProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var dbReviews = await Context.ProductReviews.AsNoTracking()
            .Where(x => x.AuthorName == request.AuthorName)
            .ToListAsync();
        dbReviews.Select(x => x.ProductId).Should()
            .BeEquivalentTo([_firstTestProduct.Id, _secondTestProduct.Id]);
    }

    [Fact]
    public async Task ShouldNotCreateReviewBecauseAuthorAlreadyReviewedProduct()
    {
        // Arrange
        var request = new CreateProductReviewDto(_firstTestReview.AuthorName, 1, "Changed my mind about it");

        // Act
        var response = await Client.PostAsJsonAsync(_firstProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Title.Should().Contain(_firstTestReview.AuthorName);

        var dbReview = await Context.ProductReviews.AsNoTracking()
            .SingleAsync(x => x.ProductId == _firstTestProduct.Id && x.AuthorName == request.AuthorName);
        dbReview.Rating.Should().Be(_firstTestReview.Rating);
        dbReview.Comment.Should().Be(_firstTestReview.Comment);
    }

    [Fact]
    public async Task ShouldNotCreateReviewBecauseProductNotFound()
    {
        // Arrange
        var productId = ProductId.New();
        var request = new CreateProductReviewDto("Petro", 4, "Plays well right out of the box");

        // Act
        var response = await Client.PostAsJsonAsync($"products/{productId}/reviews", request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var dbReviews = await Context.ProductReviews.AsNoTracking()
            .Where(x => x.ProductId == productId)
            .ToListAsync();
        dbReviews.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task ShouldNotCreateReviewBecauseRatingIsOutOfRange(int rating)
    {
        // Arrange
        var request = new CreateProductReviewDto("Petro", rating, "Plays well right out of the box");

        // Act
        var response = await Client.PostAsJsonAsync(_firstProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKey("Rating");

        var dbReviews = await Context.ProductReviews.AsNoTracking()
            .Where(x => x.ProductId == _firstTestProduct.Id)
            .ToListAsync();
        dbReviews.Should().HaveCount(2);
    }

    [Fact]
    public async Task ShouldNotCreateReviewBecauseDataIsInvalid()
    {
        // Arrange
        var request = new CreateProductReviewDto(string.Empty, 5, string.Empty);

        // Act
        var response = await Client.PostAsJsonAsync(_firstProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKeys("AuthorName", "Comment");
    }

    [Fact]
    public async Task ShouldGetReviewsOfProductNewestFirst()
    {
        // Act
        var response = await Client.GetAsync(_firstProductReviewsRoute);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();

        var responseDtos = await response.Content.ReadFromJsonAsync<List<ProductReviewDto>>(JsonOptions);
        responseDtos.Should().NotBeNull();
        responseDtos!.Select(x => x.Id).Should()
            .Equal(_secondTestReview.Id.Value, _firstTestReview.Id.Value);
    }

    [Fact]
    public async Task ShouldNotGetReviewsBecauseProductNotFound()
    {
        // Act
        var response = await Client.GetAsync($"products/{ProductId.New()}/reviews");

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldGetReviewById()
    {
        // Act
        var response = await Client.GetAsync($"{_firstProductReviewsRoute}/{_firstTestReview.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();

        var responseDto = await response.Content.ReadFromJsonAsync<ProductReviewDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Id.Should().Be(_firstTestReview.Id.Value);
        responseDto.ProductId.Should().Be(_firstTestProduct.Id.Value);
        responseDto.AuthorName.Should().Be(_firstTestReview.AuthorName);
        responseDto.Rating.Should().Be(_firstTestReview.Rating);
        responseDto.Comment.Should().Be(_firstTestReview.Comment);
    }

    [Fact]
    public async Task ShouldNotGetReviewBecauseReviewBelongsToAnotherProduct()
    {
        // Act
        var response = await Client.GetAsync($"{_secondProductReviewsRoute}/{_firstTestReview.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldUpdateReview()
    {
        // Arrange
        var request = new UpdateProductReviewDto(_firstTestReview.Id.Value, 3, "Frets need some polishing");

        // Act
        var response = await Client.PutAsJsonAsync(_firstProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var responseDto = await response.Content.ReadFromJsonAsync<ProductReviewDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Id.Should().Be(_firstTestReview.Id.Value);
        responseDto.Rating.Should().Be(request.Rating);
        responseDto.Comment.Should().Be(request.Comment);
        responseDto.UpdatedAt.Should().NotBeNull();

        var dbReview = await Context.ProductReviews.AsNoTracking()
            .FirstAsync(x => x.Id == _firstTestReview.Id);
        dbReview.Rating.Should().Be(request.Rating);
        dbReview.Comment.Should().Be(request.Comment);
        dbReview.AuthorName.Should().Be(_firstTestReview.AuthorName);
        dbReview.UpdatedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task ShouldNotUpdateReviewBecauseReviewNotFound()
    {
        // Arrange
        var request = new UpdateProductReviewDto(ProductReviewId.New().Value, 3, "Frets need some polishing");

        // Act
        var response = await Client.PutAsJsonAsync(_firstProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldNotUpdateReviewBecauseDataIsInvalid()
    {
        // Arrange
        var request = new UpdateProductReviewDto(Guid.Empty, 0, string.Empty);

        // Act
        var response = await Client.PutAsJsonAsync(_firstProductReviewsRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKeys("ReviewId", "Rating", "Comment");
    }

    [Fact]
    public async Task ShouldDeleteReview()
    {
        // Act
        var response = await Client.DeleteAsync($"{_firstProductReviewsRoute}/{_firstTestReview.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dbReviews = await Context.ProductReviews.AsNoTracking()
            .Where(x => x.ProductId == _firstTestProduct.Id)
            .ToListAsync();
        dbReviews.Select(x => x.Id).Should().Equal(_secondTestReview.Id);
    }

    [Fact]
    public async Task ShouldNotDeleteReviewBecauseReviewBelongsToAnotherProduct()
    {
        // Act
        var response = await Client.DeleteAsync($"{_secondProductReviewsRoute}/{_firstTestReview.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var dbReviewExists = await Context.ProductReviews.AsNoTracking()
            .AnyAsync(x => x.Id == _firstTestReview.Id);
        dbReviewExists.Should().BeTrue();
    }

    [Fact]
    public async Task ShouldDeleteReviewsWhenProductIsDeleted()
    {
        // Act
        var response = await Client.DeleteAsync($"products/{_firstTestProduct.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dbReviews = await Context.ProductReviews.AsNoTracking().ToListAsync();
        dbReviews.Select(x => x.Id).Should().Equal(_thirdTestReview.Id);
    }

    [Fact]
    public async Task ShouldIncludeRatingSummaryInProductDetails()
    {
        // Act
        var response = await Client.GetAsync($"products/{_firstTestProduct.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();

        var responseDto = await response.Content.ReadFromJsonAsync<ProductDetailsDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.ReviewsCount.Should().Be(2);
        responseDto.AverageRating.Should().Be(4.5);
    }

    [Fact]
    public async Task ShouldReturnEmptyRatingSummaryWhenProductHasNoReviews()
    {
        // Arrange
        Context.ProductReviews.RemoveRange(Context.ProductReviews.Where(x => x.ProductId == _secondTestProduct.Id));
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        // Act
        var response = await Client.GetAsync($"products/{_secondTestProduct.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();

        var responseDto = await response.Content.ReadFromJsonAsync<ProductDetailsDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.ReviewsCount.Should().Be(0);
        responseDto.AverageRating.Should().BeNull();
    }

    public async Task InitializeAsync()
    {
        await Context.Categories.AddAsync(_firstTestCategory);
        await Context.Products.AddRangeAsync(_firstTestProduct, _secondTestProduct);

        _firstTestReview = ProductReviewsTestData.FirstTestReview(_firstTestProduct);
        await Task.Delay(10);
        _secondTestReview = ProductReviewsTestData.SecondTestReview(_firstTestProduct);
        _thirdTestReview = ProductReviewsTestData.ThirdTestReview(_secondTestProduct);

        await Context.ProductReviews.AddRangeAsync(_firstTestReview, _secondTestReview, _thirdTestReview);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        Context.Products.RemoveRange(Context.Products);
        await Context.SaveChangesAsync();
        Context.Categories.RemoveRange(Context.Categories);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}
