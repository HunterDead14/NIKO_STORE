using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.Dtos;
using Domain.Categories;
using Domain.Products;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Categories;
using Tests.Data.ProductImages;
using Tests.Data.Products;
using Xunit;

namespace Api.Tests.Integration.Auth;

public class CatalogAccessTests : BaseIntegrationTest, IAsyncLifetime
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    private readonly Category _firstTestCategory;
    private readonly Category _secondTestCategory;
    private readonly Product _firstTestProduct;
    private readonly Product _secondTestProduct;
    private readonly ProductImage _firstTestImage;

    public CatalogAccessTests(IntegrationTestWebFactory factory) : base(factory)
    {
        _firstTestCategory = CategoriesTestData.FirstTestCategory();
        _secondTestCategory = CategoriesTestData.SecondTestCategory();
        _firstTestProduct = ProductsTestData.FirstTestProduct(_firstTestCategory);
        _secondTestProduct = ProductsTestData.SecondTestProduct(_firstTestCategory);
        _firstTestImage = ProductImagesTestData.FirstTestImage(_firstTestProduct);
    }

    [Fact]
    public async Task ShouldNotCreateProductWithoutToken()
    {
        // Arrange
        using var client = CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync("products", CreateProductRequest(), JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var dbProducts = await Context.Products.AsNoTracking().ToListAsync();
        dbProducts.Should().HaveCount(1);
    }

    [Fact]
    public async Task ShouldNotCreateProductAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");

        // Act
        var response = await client.PostAsJsonAsync("products", CreateProductRequest(), JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbProducts = await Context.Products.AsNoTracking().ToListAsync();
        dbProducts.Should().HaveCount(1);
    }

    [Fact]
    public async Task ShouldCreateProductAsAdmin()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();
        var request = CreateProductRequest();

        // Act
        var response = await client.PostAsJsonAsync("products", request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var dbProduct = await Context.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Title == request.Title);
        dbProduct.Should().NotBeNull();
    }

    [Fact]
    public async Task ShouldNotUpdateProductAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");
        var request = new UpdateProductDto(
            _firstTestProduct.Id.Value,
            "Hacked title",
            _firstTestProduct.Description,
            1,
            0,
            [_firstTestCategory.Id.Value],
            null);

        // Act
        var response = await client.PutAsJsonAsync("products", request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbProduct = await Context.Products.AsNoTracking()
            .FirstAsync(x => x.Id == _firstTestProduct.Id);
        dbProduct.Title.Should().Be(_firstTestProduct.Title);
        dbProduct.Price.Should().Be(_firstTestProduct.Price);
    }

    [Fact]
    public async Task ShouldNotDeleteProductAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");

        // Act
        var response = await client.DeleteAsync($"products/{_firstTestProduct.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbProductExists = await Context.Products.AsNoTracking()
            .AnyAsync(x => x.Id == _firstTestProduct.Id);
        dbProductExists.Should().BeTrue();
    }

    [Fact]
    public async Task ShouldNotCreateCategoryAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");
        var request = new CreateCategoryDto(_secondTestCategory.Name);

        // Act
        var response = await client.PostAsJsonAsync("categories", request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbCategoryExists = await Context.Categories.AsNoTracking()
            .AnyAsync(x => x.Name == request.Name);
        dbCategoryExists.Should().BeFalse();
    }

    [Fact]
    public async Task ShouldNotUpdateCategoryAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");
        var request = new UpdateCategoryDto(_firstTestCategory.Id.Value, _secondTestCategory.Name);

        // Act
        var response = await client.PutAsJsonAsync("categories", request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbCategory = await Context.Categories.AsNoTracking()
            .FirstAsync(x => x.Id == _firstTestCategory.Id);
        dbCategory.Name.Should().Be(_firstTestCategory.Name);
    }

    [Fact]
    public async Task ShouldNotUploadImageAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");
        var file = new ByteArrayContent(JpegBytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent { { file, "file", "guitar.jpg" } };

        // Act
        var response = await client.PostAsync($"products/{_firstTestProduct.Id}/images", form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbImages = await Context.ProductImages.AsNoTracking()
            .Where(x => x.ProductId == _firstTestProduct.Id)
            .ToListAsync();
        dbImages.Select(x => x.Id).Should().Equal(_firstTestImage.Id);
    }

    [Fact]
    public async Task ShouldNotDeleteImageAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");

        // Act
        var response = await client.DeleteAsync($"products/{_firstTestProduct.Id}/images/{_firstTestImage.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbImageExists = await Context.ProductImages.AsNoTracking()
            .AnyAsync(x => x.Id == _firstTestImage.Id);
        dbImageExists.Should().BeTrue();
    }

    [Fact]
    public async Task ShouldReadCatalogWithoutToken()
    {
        // Arrange
        using var client = CreateAnonymousClient();

        // Act
        var productsResponse = await client.GetAsync("products");
        var productResponse = await client.GetAsync($"products/{_firstTestProduct.Id}");
        var categoriesResponse = await client.GetAsync("categories");
        var imagesResponse = await client.GetAsync($"products/{_firstTestProduct.Id}/images");
        var reviewsResponse = await client.GetAsync($"products/{_firstTestProduct.Id}/reviews");

        // Assert
        productsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        productResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        categoriesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        imagesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        reviewsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ShouldNotCreateReviewWithoutToken()
    {
        // Arrange
        using var client = CreateAnonymousClient();
        var request = new CreateProductReviewDto("Anonymous", 5, "Great tone and sustain");

        // Act
        var response = await client.PostAsJsonAsync($"products/{_firstTestProduct.Id}/reviews", request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var dbReviews = await Context.ProductReviews.AsNoTracking().ToListAsync();
        dbReviews.Should().BeEmpty();
    }

    [Fact]
    public async Task ShouldCreateReviewAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");
        var request = new CreateProductReviewDto("Customer", 4, "Solid build but a bit heavy");

        // Act
        var response = await client.PostAsJsonAsync($"products/{_firstTestProduct.Id}/reviews", request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var dbReviews = await Context.ProductReviews.AsNoTracking()
            .Where(x => x.ProductId == _firstTestProduct.Id)
            .ToListAsync();
        dbReviews.Should().ContainSingle();
    }

    private CreateProductDto CreateProductRequest()
        => new(
            _secondTestProduct.Title,
            _secondTestProduct.Description,
            _secondTestProduct.Price,
            _secondTestProduct.StockQuantity,
            [_firstTestCategory.Id.Value],
            null);

    public async Task InitializeAsync()
    {
        await Context.Categories.AddAsync(_firstTestCategory);
        await Context.Products.AddAsync(_firstTestProduct);
        await Context.ProductImages.AddAsync(_firstTestImage);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        Context.ChangeTracker.Clear();
        Context.Products.RemoveRange(Context.Products);
        await Context.SaveChangesAsync();
        Context.Categories.RemoveRange(Context.Categories);
        Context.Users.RemoveRange(Context.Users);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}
