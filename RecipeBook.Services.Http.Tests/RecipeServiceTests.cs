using System.Net;
using System.Text.Json;
using Common.Http;
using Common.Models;
using Common.Pagination;
using MealPlanner.Shared.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using RecipeBook.Shared.Models;
using RichardSzalay.MockHttp;

namespace RecipeBook.Services.Http.Tests
{
    [TestFixture]
    public class RecipeServiceTests
    {
        private const string BaseAddress = "https://api.test/";
        private const string RecipePath = "api/recipe";

        private static JsonSerializerOptions JsonOptions => new(JsonSerializerDefaults.Web);

        private static RecipeService CreateService(
            MockHttpMessageHandler mockHttp,
            string token = "test-token",
            IMemoryCache? cache = null)
        {
            var httpClient = new HttpClient(mockHttp)
            {
                BaseAddress = new Uri(BaseAddress)
            };

            var tokenProvider = new Mock<ITokenProvider>();
            tokenProvider
                .Setup(t => t.GetTokenAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(token);
            var logger = Mock.Of<ILogger<RecipeService>>();

            return new RecipeService(httpClient, tokenProvider.Object, cache ?? new MemoryCache(new MemoryCacheOptions()), logger);
        }

        // ---------- GetByIdAsync ----------
        [Test]
        public async Task GetByIdAsync_ReturnsDeserializedModel_AndSendsAuthHeader()
        {
            // Arrange
            const string token = "my-jwt-token";
            var recipeId = Guid.NewGuid();
            var expected = new RecipeModel { Id = recipeId };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}*")
                .With(m =>
                {
                    var auth = m.Headers.Authorization;
                    return auth is not null
                           && auth.Scheme == "Bearer"
                           && auth.Parameter == token
                           && m.RequestUri!.Query.Contains($"id={recipeId}");
                })
                .Respond("application/json", JsonSerializer.Serialize(expected, JsonOptions));

            var service = CreateService(mockHttp, token);

            // Act
            var result = await service.GetByIdAsync(recipeId);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Id, Is.EqualTo(expected.Id));
            mockHttp.VerifyNoOutstandingExpectation();
            mockHttp.VerifyNoOutstandingRequest();
        }

        [Test]
        public async Task Given_NotFoundStatusCode_When_GetByIdAsync_Then_ReturnsNull()
        {
            // Arrange
            var recipeId = Guid.NewGuid();

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}*")
                .With(m => m.RequestUri!.Query.Contains($"id={recipeId}"))
                .Respond(HttpStatusCode.NotFound);

            var service = CreateService(mockHttp);

            // Act
            var result = await service.GetByIdAsync(recipeId);

            // Assert
            Assert.That(result, Is.Null);
            mockHttp.VerifyNoOutstandingExpectation();
            mockHttp.VerifyNoOutstandingRequest();
        }

        [Test]
        public async Task Given_FullRecipeResponseBody_When_GetByIdAsync_Then_ReturnsFullyMappedModel()
        {
            // Arrange
            var recipeId = Guid.NewGuid();
            var expected = new RecipeModel
            {
                Id = recipeId,
                Name = "Lasagna",
                ImageUrl = "https://example.test/image.jpg",
                ThumbnailUrl = "https://example.test/thumb.jpg",
                Source = "Cookbook",
                RecipeCategoryName = "Dinner",
                RecipeCategoryId = Guid.NewGuid().ToString()
            };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}*")
                .With(m => m.RequestUri!.Query.Contains($"id={recipeId}"))
                .Respond("application/json", JsonSerializer.Serialize(expected, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.GetByIdAsync(recipeId);

            // Assert
            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result!.Id, Is.EqualTo(expected.Id));
                Assert.That(result.Name, Is.EqualTo(expected.Name));
                Assert.That(result.ImageUrl, Is.EqualTo(expected.ImageUrl));
                Assert.That(result.ThumbnailUrl, Is.EqualTo(expected.ThumbnailUrl));
                Assert.That(result.Source, Is.EqualTo(expected.Source));
                Assert.That(result.RecipeCategoryName, Is.EqualTo(expected.RecipeCategoryName));
                Assert.That(result.RecipeCategoryId, Is.EqualTo(expected.RecipeCategoryId));
            }
            mockHttp.VerifyNoOutstandingExpectation();
            mockHttp.VerifyNoOutstandingRequest();
        }

        // ---------- GetEditAsync ----------
        [Test]
        public async Task GetEditAsync_ReturnsDeserializedModel_AndSendsAuthHeader()
        {
            // Arrange
            const string token = "my-jwt-token";
            var recipeId = Guid.NewGuid();
            var expected = new RecipeEditModel { Id = recipeId };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/edit*")
                .With(m =>
                {
                    var auth = m.Headers.Authorization;
                    return auth is not null
                           && auth.Scheme == "Bearer"
                           && auth.Parameter == token
                           && m.RequestUri!.Query.Contains($"id={recipeId}");
                })
                .Respond("application/json", JsonSerializer.Serialize(expected, JsonOptions));

            var service = CreateService(mockHttp, token);

            // Act
            var result = await service.GetEditAsync(recipeId);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Id, Is.EqualTo(expected.Id));
            mockHttp.VerifyNoOutstandingExpectation();
            mockHttp.VerifyNoOutstandingRequest();
        }

        // ---------- GetShoppingListProductsAsync ----------
        [Test]
        public async Task GetShoppingListProductsAsync_ReturnsList()
        {
            // Arrange
            var recipeId = Guid.NewGuid();
            var shopId = Guid.NewGuid();

            var expected = new List<ShoppingListProductEditModel>
            {
                new(),
                new()
            };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/products*")
                .With(m =>
                {
                    var q = m.RequestUri!.Query;
                    return q.Contains($"recipeId={recipeId}") && q.Contains($"shopId={shopId}");
                })
                .Respond("application/json", JsonSerializer.Serialize(expected, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.GetShoppingListProductsAsync(recipeId, shopId);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result!, Has.Count.EqualTo(expected.Count));
            mockHttp.VerifyNoOutstandingExpectation();
        }

        // ---------- SearchAsync ----------
        [Test]
        public async Task SearchAsync_DeserializesPagedList_OnSuccess()
        {
            // Arrange
            var metadata = new Metadata
            {
                PageNumber = 1,
                PageSize = 10,
                TotalCount = 2
            };

            var paged = new PagedList<RecipeModel>(
                [
                    new RecipeModel(),
                    new RecipeModel()
                ],
                metadata);

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.SearchAsync();

            // Assert
            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result!.Items, Has.Count.EqualTo(2));
                Assert.That(result.Metadata.PageNumber, Is.EqualTo(1));
            }
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task SearchAsync_Throws_OnNonSuccessStatusCode()
        {
            // Arrange
            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond(HttpStatusCode.InternalServerError);

            var service = CreateService(mockHttp);

            // Act & Assert
            await Assert.ThrowsAsync<HttpRequestException>(async () => await service.SearchAsync());
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task SearchAsync_SecondCall_ReturnsCachedResult_WithoutExtraHttpRequest()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var cache = new MemoryCache(new MemoryCacheOptions());
            var service = CreateService(mockHttp, cache: cache);

            var first = await service.SearchAsync();
            var second = await service.SearchAsync();

            Assert.That(second, Is.Not.Null);
            Assert.That(second!.Items, Has.Count.EqualTo(1));
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task AddAsync_InvalidatesCache_NextSearchHitsHttp()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });
            var addResponse = new CommandResponse { Succeeded = true };

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));
            mockHttp.Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}")
                .Respond("application/json", JsonSerializer.Serialize(addResponse, JsonOptions));
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var cache = new MemoryCache(new MemoryCacheOptions());
            var service = CreateService(mockHttp, cache: cache);

            await service.SearchAsync();
            await service.AddAsync(new RecipeEditModel { Id = Guid.NewGuid() });
            await service.SearchAsync();

            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task UpdateAsync_InvalidatesCache_NextSearchHitsHttp()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });
            var updateResponse = new CommandResponse { Succeeded = true };

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));
            mockHttp.Expect(HttpMethod.Put, $"{BaseAddress}{RecipePath}")
                .Respond("application/json", JsonSerializer.Serialize(updateResponse, JsonOptions));
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var cache = new MemoryCache(new MemoryCacheOptions());
            var service = CreateService(mockHttp, cache: cache);

            await service.SearchAsync();
            await service.UpdateAsync(new RecipeEditModel { Id = Guid.NewGuid() });
            await service.SearchAsync();

            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task DeleteAsync_InvalidatesCache_NextSearchHitsHttp()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });
            var deleteResponse = new CommandResponse { Succeeded = true };
            var deleteId = Guid.NewGuid();

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));
            mockHttp.Expect(HttpMethod.Delete, $"{BaseAddress}{RecipePath}*")
                .Respond("application/json", JsonSerializer.Serialize(deleteResponse, JsonOptions));
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var cache = new MemoryCache(new MemoryCacheOptions());
            var service = CreateService(mockHttp, cache: cache);

            await service.SearchAsync();
            await service.DeleteAsync(deleteId);
            await service.SearchAsync();

            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task SearchAsync_DifferentUsers_SharedCache_DoesNotLeakBetweenUsers()
        {
            var userAResult = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });
            var userBResult = new PagedList<RecipeModel>([new RecipeModel(), new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 2 });

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(userAResult, JsonOptions));
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(userBResult, JsonOptions));

            // Simulates the Blazor Server scenario: one IMemoryCache instance shared across
            // concurrently logged-in users of the same process.
            var sharedCache = new MemoryCache(new MemoryCacheOptions());
            var serviceForUserA = CreateService(mockHttp, token: CreateJwt("user-a"), cache: sharedCache);
            var serviceForUserB = CreateService(mockHttp, token: CreateJwt("user-b"), cache: sharedCache);

            var resultA = await serviceForUserA.SearchAsync();
            var resultB = await serviceForUserB.SearchAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resultA!.Items, Has.Count.EqualTo(1));
                Assert.That(resultB!.Items, Has.Count.EqualTo(2));
            }
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task SearchAsync_ThumbnailOnlyFilterTrue_IncludesThumbnailOnlyInFiltersQueryString()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });

            var mockHttp = new MockHttpMessageHandler();
            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .With(m => m.RequestUri!.Query.Contains("ThumbnailOnly"))
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var service = CreateService(mockHttp);

            var queryParameters = new QueryParameters<RecipeModel>
            {
                Filters = [new FilterItem("ThumbnailOnly", true, FilterOperator.Equals)]
            };

            var result = await service.SearchAsync(queryParameters);

            Assert.That(result, Is.Not.Null);
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task SearchAsync_NoThumbnailOnlyFilter_OmitsThumbnailOnlyFromFiltersQueryString()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });

            var mockHttp = new MockHttpMessageHandler();
            mockHttp
                .Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .With(m => !m.RequestUri!.Query.Contains("ThumbnailOnly"))
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var service = CreateService(mockHttp);

            var result = await service.SearchAsync();

            Assert.That(result, Is.Not.Null);
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task SearchAsync_DifferentThumbnailOnlyFilter_DoesNotShareCache()
        {
            var withThumbnails = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });
            var withFullImages = new PagedList<RecipeModel>([new RecipeModel(), new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 2 });

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .With(m => m.RequestUri!.Query.Contains("ThumbnailOnly"))
                .Respond("application/json", JsonSerializer.Serialize(withThumbnails, JsonOptions));
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .With(m => !m.RequestUri!.Query.Contains("ThumbnailOnly"))
                .Respond("application/json", JsonSerializer.Serialize(withFullImages, JsonOptions));

            var cache = new MemoryCache(new MemoryCacheOptions());
            var service = CreateService(mockHttp, cache: cache);

            var thumbnailResult = await service.SearchAsync(new QueryParameters<RecipeModel>
            {
                Filters = [new FilterItem("ThumbnailOnly", true, FilterOperator.Equals)]
            });
            var fullImageResult = await service.SearchAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(thumbnailResult!.Items, Has.Count.EqualTo(1));
                Assert.That(fullImageResult!.Items, Has.Count.EqualTo(2));
            }
            mockHttp.VerifyNoOutstandingExpectation();
        }

        private static string CreateJwt(string userId)
        {
            var header = Base64UrlEncode("{\"alg\":\"none\",\"typ\":\"JWT\"}"u8.ToArray());
            var payload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new { sub = userId }));
            return $"{header}.{payload}.signature";
        }

        private static string Base64UrlEncode(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        // ---------- AddAsync ----------
        [Test]
        public async Task AddAsync_PostsModel_AndReturnsCommandResponse()
        {
            // Arrange
            var model = new RecipeEditModel { Id = Guid.NewGuid() };
            var expectedResponse = new CommandResponse { Succeeded = true, Message = "ok" };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}")
                .With(m =>
                {
                    var body = m.Content!.ReadAsStringAsync().Result;
                    var deserialized = JsonSerializer.Deserialize<RecipeEditModel>(body, JsonOptions);
                    return deserialized is not null && deserialized.Id == model.Id;
                })
                .Respond("application/json", JsonSerializer.Serialize(expectedResponse, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.AddAsync(model);

            // Assert
            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result!.Succeeded, Is.True);
                Assert.That(result.Message, Is.EqualTo("ok"));
            }
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task AddAsync_Throws_OnNonSuccessStatusCode()
        {
            // Arrange
            var model = new RecipeEditModel { Id = Guid.NewGuid() };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}")
                .Respond(HttpStatusCode.BadRequest);

            var service = CreateService(mockHttp);

            // Act & Assert
            await Assert.ThrowsAsync<HttpRequestException>(async () => await service.AddAsync(model));
            mockHttp.VerifyNoOutstandingExpectation();
        }

        // ---------- UpdateAsync ----------
        [Test]
        public async Task UpdateAsync_PutsModel_AndReturnsCommandResponse()
        {
            // Arrange
            var model = new RecipeEditModel { Id = Guid.NewGuid() };
            var expectedResponse = new CommandResponse { Succeeded = true };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Put, $"{BaseAddress}{RecipePath}")
                .With(m =>
                {
                    var body = m.Content!.ReadAsStringAsync().Result;
                    var deserialized = JsonSerializer.Deserialize<RecipeEditModel>(body, JsonOptions);
                    return deserialized is not null && deserialized.Id == model.Id;
                })
                .Respond("application/json", JsonSerializer.Serialize(expectedResponse, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.UpdateAsync(model);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Succeeded, Is.True);
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task UpdateAsync_Throws_OnNonSuccessStatusCode()
        {
            // Arrange
            var model = new RecipeEditModel { Id = Guid.NewGuid() };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Put, $"{BaseAddress}{RecipePath}")
                .Respond(HttpStatusCode.BadRequest);

            var service = CreateService(mockHttp);

            // Act & Assert
            await Assert.ThrowsAsync<HttpRequestException>(async () => await service.UpdateAsync(model));
            mockHttp.VerifyNoOutstandingExpectation();
        }

        // ---------- DeleteAsync ----------
        [Test]
        public async Task DeleteAsync_SendsDeleteWithId_AndReturnsCommandResponse()
        {
            // Arrange
            var id = Guid.NewGuid();
            var expectedResponse = new CommandResponse { Succeeded = true };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Delete, $"{BaseAddress}{RecipePath}*")
                .With(m => m.RequestUri!.Query.Contains($"id={id}"))
                .Respond("application/json", JsonSerializer.Serialize(expectedResponse, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.DeleteAsync(id);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Succeeded, Is.True);
            mockHttp.VerifyNoOutstandingExpectation();
        }

        // ---------- ShareAsync ----------
        [Test]
        public async Task ShareAsync_PostsModel_AndReturnsCommandResponse()
        {
            // Arrange
            var recipeId = Guid.NewGuid();
            const string targetUserId = "user2";
            var expectedResponse = new CommandResponse { Succeeded = true, Message = "ok" };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}/share")
                .With(m =>
                {
                    var body = m.Content!.ReadAsStringAsync().Result;
                    var deserialized = JsonSerializer.Deserialize<RecipeShareModel>(body, JsonOptions);
                    return deserialized is not null && deserialized.RecipeId == recipeId && deserialized.TargetUserId == targetUserId;
                })
                .Respond("application/json", JsonSerializer.Serialize(expectedResponse, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.ShareAsync(recipeId, targetUserId);

            // Assert
            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result!.Succeeded, Is.True);
                Assert.That(result.Message, Is.EqualTo("ok"));
            }
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ShareAsync_Throws_OnNonSuccessStatusCode()
        {
            // Arrange
            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}/share")
                .Respond(HttpStatusCode.BadRequest);

            var service = CreateService(mockHttp);

            // Act & Assert
            await Assert.ThrowsAsync<HttpRequestException>(async () => await service.ShareAsync(Guid.NewGuid(), "user2"));
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ShareAsync_InvalidatesCache_NextSearchHitsHttp()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });
            var shareResponse = new CommandResponse { Succeeded = true };

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));
            mockHttp.Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}/share")
                .Respond("application/json", JsonSerializer.Serialize(shareResponse, JsonOptions));
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var cache = new MemoryCache(new MemoryCacheOptions());
            var service = CreateService(mockHttp, cache: cache);

            await service.SearchAsync();
            await service.ShareAsync(Guid.NewGuid(), "user2");
            await service.SearchAsync();

            mockHttp.VerifyNoOutstandingExpectation();
        }

        // ---------- ShareAllAsync ----------
        [Test]
        public async Task ShareAllAsync_PostsModel_AndReturnsJobStartedModel()
        {
            // Arrange
            const string targetUserId = "user2";
            var jobId = Guid.NewGuid();
            var expectedResponse = new JobStartedCommandResponse { Succeeded = true, JobId = jobId };

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}/shareall")
                .With(m =>
                {
                    var body = m.Content!.ReadAsStringAsync().Result;
                    var deserialized = JsonSerializer.Deserialize<RecipeShareAllModel>(body, JsonOptions);
                    return deserialized is not null && deserialized.TargetUserId == targetUserId;
                })
                .Respond("application/json", JsonSerializer.Serialize(expectedResponse, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            var result = await service.ShareAllAsync(targetUserId);

            // Assert
            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result!.Succeeded, Is.True);
                Assert.That(result.JobId, Is.EqualTo(jobId));
            }
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ShareAllAsync_WithFilters_IncludesFiltersInPostedModel()
        {
            // Arrange
            const string targetUserId = "user2";
            var filters = new List<FilterItem> { new("Name", "Soup", FilterOperator.Contains, StringComparison.OrdinalIgnoreCase) };
            var expectedResponse = new CommandResponse { Succeeded = true };

            var mockHttp = new MockHttpMessageHandler();

            RecipeShareAllModel? captured = null;
            mockHttp
                .Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}/shareall")
                .With(m =>
                {
                    var body = m.Content!.ReadAsStringAsync().Result;
                    captured = JsonSerializer.Deserialize<RecipeShareAllModel>(body, JsonOptions);
                    return captured is not null;
                })
                .Respond("application/json", JsonSerializer.Serialize(expectedResponse, JsonOptions));

            var service = CreateService(mockHttp);

            // Act
            await service.ShareAllAsync(targetUserId, filters);

            // Assert
            Assert.That(captured, Is.Not.Null);
            Assert.That(captured!.Filters, Is.Not.Null);
            Assert.That(captured.Filters!.Single().PropertyName, Is.EqualTo("Name"));
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ShareAllAsync_Throws_OnNonSuccessStatusCode()
        {
            // Arrange
            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}/shareall")
                .Respond(HttpStatusCode.BadRequest);

            var service = CreateService(mockHttp);

            // Act & Assert
            await Assert.ThrowsAsync<HttpRequestException>(async () => await service.ShareAllAsync("user2"));
            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task ShareAllAsync_InvalidatesCache_NextSearchHitsHttp()
        {
            var paged = new PagedList<RecipeModel>([new RecipeModel()], new Metadata { PageNumber = 1, PageSize = 10, TotalCount = 1 });
            var shareAllResponse = new JobStartedCommandResponse { Succeeded = true, JobId = Guid.NewGuid() };

            var mockHttp = new MockHttpMessageHandler();
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));
            mockHttp.Expect(HttpMethod.Post, $"{BaseAddress}{RecipePath}/shareall")
                .Respond("application/json", JsonSerializer.Serialize(shareAllResponse, JsonOptions));
            mockHttp.Expect(HttpMethod.Get, $"{BaseAddress}{RecipePath}/search*")
                .Respond("application/json", JsonSerializer.Serialize(paged, JsonOptions));

            var cache = new MemoryCache(new MemoryCacheOptions());
            var service = CreateService(mockHttp, cache: cache);

            await service.SearchAsync();
            await service.ShareAllAsync("user2");
            await service.SearchAsync();

            mockHttp.VerifyNoOutstandingExpectation();
        }

        [Test]
        public async Task DeleteAsync_Throws_OnNonSuccessStatusCode()
        {
            // Arrange
            var id = Guid.NewGuid();

            var mockHttp = new MockHttpMessageHandler();

            mockHttp
                .Expect(HttpMethod.Delete, $"{BaseAddress}{RecipePath}*")
                .With(m => m.RequestUri!.Query.Contains($"id={id}"))
                .Respond(HttpStatusCode.NotFound);

            var service = CreateService(mockHttp);

            // Act & Assert
            await Assert.ThrowsAsync<HttpRequestException>(async () => await service.DeleteAsync(id));
            mockHttp.VerifyNoOutstandingExpectation();
        }
    }
}
