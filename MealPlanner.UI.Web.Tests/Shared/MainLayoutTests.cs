using System.Reflection;
using System.Security.Claims;
using BlazorBootstrap;
using Bunit;
using Bunit.TestDoubles;
using Identity.Services.Http;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Web.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace MealPlanner.UI.Web.Tests.Shared
{
    [TestFixture]
    public class MainLayoutTests
    {
        private BunitAuthorizationContext _authContext;
        private BunitContext _ctx = null!;
        private Mock<IMealPlanService> _mealPlanServiceMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _authContext = _ctx.AddAuthorization();
            _authContext.SetNotAuthorized();

            _ctx.Services.AddScoped<ModalService>();
            _ctx.Services.AddScoped<ToastService>();
            _ctx.Services.AddScoped<PreloadService>();

            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.modal.initialize", _ => true);
            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.alert.initialize", _ => true);

            var authServiceMock = new Mock<IAuthenticationService>(MockBehavior.Loose);
            var userServiceMock = new Mock<IApplicationUserService>(MockBehavior.Loose);
            _mealPlanServiceMock = new Mock<IMealPlanService>(MockBehavior.Loose);

            _ctx.Services.AddSingleton(authServiceMock.Object);
            _ctx.Services.AddSingleton(userServiceMock.Object);
            _ctx.Services.AddSingleton(_mealPlanServiceMock.Object);

            _ctx.Services.AddLogging();
        }

        [TearDown]
        public void TearDown()
        {
            _ctx.Dispose();
        }

        [Test]
        public async Task ShowError_SetsErrorState_AndMessage_AndClearsInfo()
        {
            // Arrange
            var cut = _ctx.Render<MainLayout>();

            // Act
            await cut.InvokeAsync(() => cut.Instance.ShowErrorAsync("Something went wrong"));

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.IsErrorActive, Is.True);
                Assert.That(cut.Instance.IsInfoActive, Is.False);
                Assert.That(cut.Instance.Message, Is.EqualTo("Something went wrong"));
                Assert.That(cut.Markup, Does.Contain("Something went wrong"));
            }
        }

        [Test]
        public async Task ShowInfo_SetsInfoState_AndMessage_AndClearsError()
        {
            // Arrange
            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => cut.Instance.ShowErrorAsync("Old error"));

            // Act
            await cut.InvokeAsync(() => cut.Instance.ShowInfoAsync("Informational message"));

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.IsErrorActive, Is.False);
                Assert.That(cut.Instance.IsInfoActive, Is.True);
                Assert.That(cut.Instance.Message, Is.EqualTo("Informational message"));
                Assert.That(cut.Markup, Does.Contain("Informational message"));
            }
        }

        [Test]
        public async Task HideError_ClearsFlags_AndMessage()
        {
            // Arrange
            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => cut.Instance.ShowErrorAsync("Error message"));

            // Act
            await cut.InvokeAsync(() => cut.Instance.HideErrorAsync());

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.IsErrorActive, Is.False);
                Assert.That(cut.Instance.IsInfoActive, Is.False);
                Assert.That(cut.Instance.Message, Is.Null);
                Assert.That(cut.Instance.HasMessage, Is.False);
            }
        }

        [Test]
        public async Task HideInfo_ClearsFlags_AndMessage()
        {
            // Arrange
            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => cut.Instance.ShowInfoAsync("Info message"));

            // Act
            await cut.InvokeAsync(() => cut.Instance.HideInfoAsync());

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.IsInfoActive, Is.False);
                Assert.That(cut.Instance.IsErrorActive, Is.False);
                Assert.That(cut.Instance.Message, Is.Null);
                Assert.That(cut.Instance.HasMessage, Is.False);
            }
        }

        [Test]
        public async Task ShowError_AfterShowInfo_OverridesInfoState()
        {
            // Arrange
            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => cut.Instance.ShowInfoAsync("Info first"));

            // Act
            await cut.InvokeAsync(() => cut.Instance.ShowErrorAsync("Error now"));

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.IsErrorActive, Is.True);
                Assert.That(cut.Instance.IsInfoActive, Is.False);
                Assert.That(cut.Instance.Message, Is.EqualTo("Error now"));
            }
        }

        [Test]
        public async Task ShowInfo_AfterShowError_OverridesErrorState()
        {
            // Arrange
            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => cut.Instance.ShowErrorAsync("Error first"));

            // Act
            await cut.InvokeAsync(() => cut.Instance.ShowInfoAsync("Info now"));

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.IsErrorActive, Is.False);
                Assert.That(cut.Instance.IsInfoActive, Is.True);
                Assert.That(cut.Instance.Message, Is.EqualTo("Info now"));
            }
        }

        // ---------- Current meal plan banner ----------

        [Test]
        public async Task OnInitializedAsync_WhenMealPlanExists_ShowsMealPlanNameAsLink()
        {
            // Arrange
            _authContext.SetAuthorized("member1");
            var id = Guid.NewGuid();
            var plan = new MealPlanModel { Id = id, Name = "Week 20 Menu" };
            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(plan);

            // Act
            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => Task.CompletedTask); // flush async init

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Contain("This week's menu"));
                Assert.That(cut.Markup, Does.Contain("Week 20 Menu"));
                Assert.That(cut.Markup, Does.Contain($"mealplans/mealplanedit/{id}"));
                Assert.That(cut.Markup, Does.Not.Contain("You have not created"));
            }
        }

        [Test]
        public async Task OnInitializedAsync_WhenAuthenticatedAndNoMealPlan_ShowsCreateMessage()
        {
            // Arrange
            _authContext.SetAuthorized("member1");
            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync((MealPlanModel?)null);

            // Act
            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => Task.CompletedTask);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Contain("You have not created a menu for this week yet"));
                Assert.That(cut.Markup, Does.Contain("mealplans/mealplanedit/"));
                Assert.That(cut.Markup, Does.Not.Contain("This week's menu"));
            }
        }

        // Exercised without bunit rendering (bare instance + reflection) so the real 1s/2s retry
        // backoff delays don't have to run through bunit's render/JSInterop pipeline (BlazorBootstrap's
        // Modal issues its own JS calls on every render, which turns a multi-second wait into flaky JSInterop failures).
        [Test]
        public async Task OnInitializedAsync_AuthenticatedButAllLoadAttemptsFail_MarksLoadAsFailed_AndLeavesPlanNull()
        {
            // Arrange
            var layout = new MainLayout
            {
                MealPlanService = _mealPlanServiceMock.Object,
                Logger = Mock.Of<ILogger<MainLayout>>(),
                AuthenticationStateTask = Task.FromResult(AuthenticatedState("member1"))
            };
            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("Persistent failure"));

            // Act
            await InvokeOnInitializedAsync(layout);

            // Assert — a failed load must not be mistaken for "authenticated user has no menu yet"
            using (Assert.EnterMultipleScope())
            {
                Assert.That(GetPrivateField<bool>(layout, "_loadFailed"), Is.True);
                Assert.That(GetPrivateField<MealPlanModel?>(layout, "_currentMealPlan"), Is.Null);
            }
            _mealPlanServiceMock.Verify(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
        }

        [Test]
        public void OnInitializedAsync_WhenNotAuthenticated_NeverCallsMealPlanService()
        {
            // Arrange — SetUp already calls SetNotAuthorized()

            // Act
            var cut = _ctx.Render<MainLayout>();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Not.Contain("This week's menu"));
                Assert.That(cut.Markup, Does.Not.Contain("You have not created"));
            }
            _mealPlanServiceMock.Verify(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task OnInitializedAsync_FailsThenSucceeds_RetriesAndPopulatesPlan()
        {
            // Arrange
            var layout = new MainLayout
            {
                MealPlanService = _mealPlanServiceMock.Object,
                Logger = Mock.Of<ILogger<MainLayout>>(),
                AuthenticationStateTask = Task.FromResult(AuthenticatedState("member1"))
            };
            var id = Guid.NewGuid();
            _mealPlanServiceMock
                .SetupSequence(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("Transient failure"))
                .ReturnsAsync(new MealPlanModel { Id = id, Name = "Week 21 Menu" });

            // Act
            await InvokeOnInitializedAsync(layout);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(GetPrivateField<bool>(layout, "_loadFailed"), Is.False);
                Assert.That(GetPrivateField<MealPlanModel?>(layout, "_currentMealPlan")?.Name, Is.EqualTo("Week 21 Menu"));
            }
            _mealPlanServiceMock.Verify(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        private static AuthenticationState AuthenticatedState(string userName) =>
            new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, userName)], "TestAuth")));

        private static Task InvokeOnInitializedAsync(MainLayout layout)
        {
            var method = typeof(MainLayout).GetMethod("OnInitializedAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
            return (Task)method.Invoke(layout, null)!;
        }

        private static T GetPrivateField<T>(MainLayout layout, string fieldName)
        {
            var field = typeof(MainLayout).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance)!;
            return (T)field.GetValue(layout)!;
        }

        // ---------- RefreshCurrentMealPlanAsync ----------

        [Test]
        public async Task RefreshCurrentMealPlanAsync_UpdatesLabelWhenPlanBecomesAvailable()
        {
            // Arrange — first call (OnInitializedAsync) returns null, second call (refresh) returns a plan
            _authContext.SetAuthorized("member1");
            var id = Guid.NewGuid();
            _mealPlanServiceMock
                .SetupSequence(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync((MealPlanModel?)null)
                .ReturnsAsync(new MealPlanModel { Id = id, Name = "Meniu 2025/23" });

            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => Task.CompletedTask);

            Assert.That(cut.Markup, Does.Not.Contain("This week's menu"),
                "Label should be absent before refresh.");

            // Act
            await cut.InvokeAsync(() => cut.Instance.RefreshCurrentMealPlanAsync());

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Contain("This week's menu"));
                Assert.That(cut.Markup, Does.Contain("Meniu 2025/23"));
                Assert.That(cut.Markup, Does.Contain($"mealplans/mealplanedit/{id}"));
            }
        }

        [Test]
        public async Task RefreshCurrentMealPlanAsync_ClearsLabelWhenPlanIsDeleted()
        {
            // Arrange — first call returns a plan, second call (after delete) returns null
            _authContext.SetAuthorized("member1");
            _mealPlanServiceMock
                .SetupSequence(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MealPlanModel { Id = Guid.NewGuid(), Name = "Meniu 2025/1" })
                .ReturnsAsync((MealPlanModel?)null);

            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => Task.CompletedTask);

            Assert.That(cut.Markup, Does.Contain("This week's menu"),
                "Label should be present before refresh.");

            // Act
            await cut.InvokeAsync(() => cut.Instance.RefreshCurrentMealPlanAsync());

            // Assert — plan gone, "not yet created" prompt appears
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Not.Contain("This week's menu"));
                Assert.That(cut.Markup, Does.Contain("You have not created"));
            }
        }

        [Test]
        public async Task RefreshCurrentMealPlanAsync_WhenServiceThrows_KeepsPreviousPlanDisplayed()
        {
            // Arrange — initial load succeeds with a plan, refresh then fails
            _authContext.SetAuthorized("member1");
            var id = Guid.NewGuid();
            _mealPlanServiceMock
                .SetupSequence(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MealPlanModel { Id = id, Name = "Meniu 2025/1" })
                .ThrowsAsync(new HttpRequestException("boom"));

            var cut = _ctx.Render<MainLayout>();
            await cut.InvokeAsync(() => Task.CompletedTask);

            Assert.That(cut.Markup, Does.Contain("Meniu 2025/1"), "Label should be present before refresh.");

            // Act — the throwing refresh is swallowed internally and must not blank out the UI
            await cut.InvokeAsync(() => cut.Instance.RefreshCurrentMealPlanAsync());

            // Assert — previously loaded plan remains displayed
            Assert.That(cut.Markup, Does.Contain("Meniu 2025/1"));
        }

        [Test]
        public void Layout_Cascades_IMessageComponent_ToChildren()
        {
            // Arrange
            const string childMessage = "Message from child";

            var cut = _ctx.Render<MainLayout>(parameters =>
            {
                parameters.Add(p => p.Body, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<MessageConsumer>(0);
                    builder.AddAttribute(1, nameof(MessageConsumer.Message), childMessage);
                    builder.CloseComponent();
                }));
            });

            using (Assert.EnterMultipleScope())
            {
                // Assert: child used the cascaded IMessageComponent to call ShowInfo
                Assert.That(cut.Instance.IsInfoActive, Is.True);
                Assert.That(cut.Instance.IsErrorActive, Is.False);
                Assert.That(cut.Instance.Message, Is.EqualTo(childMessage));
                Assert.That(cut.Markup, Does.Contain(childMessage));
            }
        }
    }
}
