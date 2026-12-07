using System.Reflection;
using System.Text;
using AutoMapper;
using Common.Data.DataContext;
using Common.Data.Profiles;
using Common.Data.Repository;
using Common.Data.TableConfigurations;
using Common.Services.Jobs;
using Common.Services.Jobs.Hubs;
using Common.Services.Pdf;
using Duende.IdentityModel;
using Identity.Data.Profiles;
using Identity.Data.TableConfigurations;
using MealPlanner.Api.Abstractions;
using MealPlanner.Api.Repositories;
using MealPlanner.Api.Services;
using MealPlanner.Data.Profiles;
using MealPlanner.Data.TableConfigurations;
using MealPlanner.Shared.Models;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using RecipeBook.Data.Profiles;
using RecipeBook.Data.TableConfigurations;
using Serilog;

namespace MealPlanner.Api
{
    public class Startup(IConfiguration configuration) : Common.Core.Startup(configuration)
    {
        protected override void RegisterTableConfigurationAssemblies(IServiceCollection services)
        {
            services.AddSingleton(new TableConfigurationAssemblies([
                typeof(RecipeTableConfiguration).Assembly,
                typeof(MealPlanTableConfiguration).Assembly,
                typeof(RefreshTokenTableConfiguration).Assembly,
                typeof(JobTableConfiguration).Assembly
            ]));
        }

        protected override void ConfigureMapper(IMapperConfigurationExpression cfg)
        {
            cfg.AddProfile<ProductProfile>();
            cfg.AddProfile<RecipeIngredientProfile>();
            cfg.AddProfile<ProductCategoryProfile>();
            cfg.AddProfile<MealPlanProfile>();
            cfg.AddProfile<RecipeProfile>();
            cfg.AddProfile<RecipeCategoryProfile>();
            cfg.AddProfile<UnitProfile>();
            cfg.AddProfile<ShoppingListProfile>();
            cfg.AddProfile<ShoppingListProductProfile>();
            cfg.AddProfile<ShopProfile>();
            cfg.AddProfile<ShopDisplaySequenceProfile>();
            cfg.AddProfile<ApplicationUserProfile>();
            cfg.AddProfile<JobProfile>();
        }

        protected override void RegisterServices(IServiceCollection services)
        {
            services.AddSingleton<RecipeBookClientConfig>();
            services.AddSingleton<IPdfBuilder<MealPlanEditModel>, MealPlanPdfBuilder>();

            services.AddHttpClient<IRecipeBookClient, RecipeBookClient>()
                .ConfigureHttpClient(ConfigureRecipeBookClient);

            services.AddSignalR();
            services.AddSingleton<IJobQueue, JobQueue>();
            services.AddScoped<IJobProgressNotifier, JobProgressNotifier>();
            services.AddScoped<IJobProcessor, ShopJobProcessor>();
            services.AddHostedService<JobDispatcherService>();

            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(Common.Core.ValidationBehavior<,>));

            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "MealPlanner API",
                    Version = "v1"
                });

                c.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Description = "Enter 'Bearer {token}'",
                    In = ParameterLocation.Header,
                    Type = SecuritySchemeType.Http,
                    Scheme = JwtBearerDefaults.AuthenticationScheme,
                    BearerFormat = "JWT"
                });

                c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document)] = [Common.Constants.MealPlanner.ApiScope]
                });
            });
        }

        protected override void RegisterRepositories(IServiceCollection services)
        {
            services.AddScoped<IMealPlanRepository, MealPlanRepository>();
            services.AddScoped<IShoppingListRepository, ShoppingListRepository>();
            services.AddScoped<IShopRepository, ShopRepository>();
            services.AddScoped<IJobRepository, JobRepository>();

            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = IdentityConstants.ApplicationScheme;
                    options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
                })
                .AddCookie(IdentityConstants.ApplicationScheme, options =>
                {
                    options.LoginPath = "/identities/login";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                    options.Cookie.SameSite = SameSiteMode.Strict;
                })
                .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = Common.Constants.MealPlanner.Issuer,
                        ValidAudience = Common.Constants.MealPlanner.ApiScope,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Configuration["Jwt:SigningKey"]!)),
                    };
                });
            services.AddAuthorizationBuilder()
                .AddPolicy(Common.Constants.MealPlanner.PolicyScope, policy =>
                {
                    policy.AddAuthenticationSchemes(
                        JwtBearerDefaults.AuthenticationScheme,
                        IdentityConstants.ApplicationScheme);
                    policy.RequireAuthenticatedUser();
                    policy.RequireClaim(JwtClaimTypes.Scope, Common.Constants.MealPlanner.ApiScope);
                });
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();

                app.UseSwagger();
                app.UseSwaggerUI(c =>
                {
                    c.SwaggerEndpoint("/swagger/v1/swagger.json", "MealPlanner API v1");
                    c.RoutePrefix = "swagger";
                });
            }

            app.UseSerilogRequestLogging();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapHub<JobProgressHub>("/hubs/job-progress");
            });
        }

        private void ConfigureRecipeBookClient(IServiceProvider serviceProvider, HttpClient httpClient)
        {
            var clientConfig = serviceProvider.GetRequiredService<RecipeBookClientConfig>();
            httpClient.BaseAddress = clientConfig.BaseUrl;
            httpClient.Timeout = TimeSpan.FromSeconds(clientConfig.Timeout);
        }
    }
}