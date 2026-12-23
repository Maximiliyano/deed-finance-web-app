using System.Net;
using Deed.Application.Abstractions.Behaviours;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.Auth.Picture;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankNotifications.Ai;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankContacts.Reapply;
using Deed.Application.BankRules;
using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Service;
using Deed.Application.BudgetEstimations.Recurring;
using Deed.Application.Goals.Planning;
using Deed.Application.Reminders;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Deed.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplication(IConfiguration configuration)
        {
            services.AddSettings(configuration);

            services.AddAuth(configuration);

            services.AddMediatrDependencies();

            services.AddScoped<IExchangeRateProvider, ExchangeRateProvider>();

            services.AddValidatorsFromAssembly(AssemblyReference.Assembly, includeInternalTypes: true);

            services.AddHttpClient<IExchangeHttpService, ExchangeHttpService>()
                .AddStandardResilienceHandler();

            services.AddHttpClient<IProfilePictureService, ProfilePictureService>(client =>
                client.Timeout = TimeSpan.FromSeconds(10));

            services.AddHttpClient<IPrivatAutoclientService, PrivatAutoclientService>()
                .AddStandardResilienceHandler(options =>
                    options.Retry.ShouldHandle = args => ValueTask.FromResult(
                        args.Outcome.Result?.StatusCode != HttpStatusCode.TooManyRequests
                        && HttpClientResiliencePredicates.IsTransient(args.Outcome)));

            services.AddHttpClient<IMonobankService, MonobankService>(client =>
                client.Timeout = TimeSpan.FromSeconds(15));

            services.AddTransient<IBankStatementProvider>(sp => sp.GetRequiredService<IPrivatAutoclientService>());

            services.AddTransient<IBankStatementProvider>(sp => sp.GetRequiredService<IMonobankService>());

            services.AddScoped<IMonobankWebhookRegistrar, MonobankWebhookRegistrar>();

            services.AddScoped<IBankCategorySuggester, BankCategorySuggester>();
            services.AddHttpClient<ICategoryClassifier, AnthropicCategoryClassifier>((provider, client) =>
            {
                var settings = provider.GetRequiredService<IOptions<AnthropicSettings>>().Value;

                client.BaseAddress = new Uri(settings.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds);
            });
            services.AddScoped<IAiCategorySuggestion, AiCategorySuggestion>();
            services.AddScoped<BankRuleManager>();

            services.AddScoped<BankCountedRecords>();
            services.AddScoped<BankNotificationConverter>();
            services.AddScoped<IBankTransferImporter, BankTransferImporter>();
            services.AddScoped<IBankDebtImporter, BankDebtImporter>();
            services.AddScoped<IBankOwnTransferImporter, BankOwnTransferImporter>();
            services.AddScoped<IBankPersonImporter, BankPersonImporter>();
            services.AddScoped<IBankAutomation, BankAutomation>();
            services.AddScoped<BankContactReapplyExecutor>();
            services.AddScoped<IBankTransactionImporter, BankTransactionImporter>();

            services.AddScoped<IBankHistoryCapitalImporter, BankHistoryCapitalImporter>();

            services.AddScoped<IManagedCapitalBalanceAligner, ManagedCapitalBalanceAligner>();

            services.AddScoped<IBankConnectionCapitalGenerator, BankConnectionCapitalGenerator>();

            services.AddScoped<IBankConnectionGateway, BankConnectionGateway>();

            services.AddScoped<IBankNotificationIngestor, BankNotificationIngestor>();

            services.AddScoped<IBankBackfillService, BankBackfillService>();

            services.AddScoped<IBankConnectionConnector, BankConnectionConnector>();

            services.AddScoped<IBankTransactionSyncService, BankTransactionSyncService>();

            services.AddScoped<IBankAccountRefreshService, BankAccountRefreshService>();

            services.AddScoped<IReminderDigestService, ReminderDigestService>();

            services.AddScoped<IRecurringBudgetEstimationService, RecurringBudgetEstimationService>();

            services.AddScoped<IGoalEstimationRecalculator, GoalEstimationRecalculator>();

            return services;
        }

        private void AddAuth(IConfiguration configuration)
        {
            services.AddScoped<IUser, User>();

            var authSettings = configuration.GetRequiredSection(nameof(AuthSettings)).Get<AuthSettings>()
                ?? throw new InvalidOperationException($"{nameof(AuthSettings)} could not be read.");

            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    options.DefaultChallengeScheme = AuthConstants.AuthenticationScheme;
                })
                .AddCookie(options =>
                {
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

                    options.ExpireTimeSpan = TimeSpan.FromHours(AuthConstants.SessionHours);
                    options.SlidingExpiration = true;
                })
                .AddOpenIdConnect(AuthConstants.AuthenticationScheme, options =>
                {
                    options.Authority = authSettings.Domain;
                    options.ClientId = authSettings.ClientId;
                    options.ClientSecret = authSettings.ClientSecret;
                    options.ResponseType = AuthConstants.ResponseType;
                    options.SaveTokens = false;
                    options.MapInboundClaims = false;

                    options.Scope.Clear();
                    options.Scope.Add("openid");
                    options.Scope.Add("profile");
                    options.Scope.Add("email");
                
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        NameClaimType = "name",
                        RoleClaimType = authSettings.RolesClaim
                    };


                    options.Events.OnRedirectToIdentityProvider = ctx =>
                    {
                        ctx.ProtocolMessage.SetParameter("audience", authSettings.Audience);
                    
                        var isExplicitLogin = ctx.Properties.Items.ContainsKey(AuthConstants.ExplicitLoginKey);
                        if (ctx.Request.Path.StartsWithSegments("/api") && !isExplicitLogin)
                        {
                            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            ctx.HandleResponse();
                        }

                        return Task.CompletedTask;
                    };
                });

            services.AddAuthorizationBuilder()
                .AddPolicy(AuthConstants.AdminOnlyPolicy, p => p.RequireRole(AuthRolesConstants.Admin));
        }

        private IServiceCollection AddMediatrDependencies()
        {
            services.AddMediatR(config =>
            {
                config.RegisterServicesFromAssembly(AssemblyReference.Assembly);

                config.AddOpenBehavior(typeof(ValidationPipelineBehavior<,>));

                config.AddOpenBehavior(typeof(RequestLoggingPipelineBehavior<,>));
            });

            return services;
        }

        private IServiceCollection AddSettings(IConfiguration configuration)
        {
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                                     | ForwardedHeaders.XForwardedProto
                                     | ForwardedHeaders.XForwardedHost;
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
            });

            services.Configure<BankSettings>(configuration.GetRequiredSection(nameof(BankSettings)));
        
            services.Configure<WebUrlSettings>(configuration.GetRequiredSection(nameof(WebUrlSettings)));

            services.Configure<BackgroundJobsSettings>(configuration.GetRequiredSection(nameof(BackgroundJobsSettings)));

            services.Configure<MemoryCacheSettings>(configuration.GetRequiredSection(nameof(MemoryCacheSettings)));

            services.Configure<AuthSettings>(configuration.GetRequiredSection(nameof(AuthSettings)));

            services.Configure<SmtpSettings>(configuration.GetRequiredSection(nameof(SmtpSettings)));

            services.Configure<PrivatAutoclientSettings>(configuration.GetRequiredSection(nameof(PrivatAutoclientSettings)));

            services.Configure<MonobankPersonalSettings>(configuration.GetRequiredSection(nameof(MonobankPersonalSettings)));

            services.Configure<MonobankWebhookSettings>(configuration.GetRequiredSection(nameof(MonobankWebhookSettings)));

            services.Configure<SoftDeleteSettings>(configuration.GetRequiredSection(nameof(SoftDeleteSettings)));

            services.Configure<AnthropicSettings>(configuration.GetRequiredSection(nameof(AnthropicSettings)));

            services.Configure<BankPairingSettings>(configuration.GetRequiredSection(nameof(BankPairingSettings)));

            services.Configure<ProxySettings>(configuration.GetRequiredSection(nameof(ProxySettings)));

            services.Configure<RateLimitSettings>(configuration.GetRequiredSection(nameof(RateLimitSettings)));

            return services;
        }
    }
}
