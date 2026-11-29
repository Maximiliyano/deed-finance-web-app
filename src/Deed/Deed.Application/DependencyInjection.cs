using System.Net;
using Deed.Application.Abstractions.Behaviours;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.Auth.Picture;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankConnections.Statements;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Service;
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

            services.AddAuth();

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

            services.AddScoped<IBankCategorySuggester, BankCategorySuggester>();
            services.AddScoped<IBankTransactionImporter, BankTransactionImporter>();

            services.AddScoped<IBankHistoryCapitalImporter, BankHistoryCapitalImporter>();

            services.AddScoped<IOwnTransferMatcher, OwnTransferMatcher>();

            services.AddScoped<IManagedCapitalBalanceAligner, ManagedCapitalBalanceAligner>();

            services.AddScoped<IBankConnectionCapitalGenerator, BankConnectionCapitalGenerator>();

            services.AddSingleton<IStatementFileParser, StatementFileParser>();

            services.AddScoped<IStatementMailImportService, StatementMailImportService>();

            services.AddScoped<IBankTransactionSyncService, BankTransactionSyncService>();

            services.AddScoped<IBankAccountRefreshService, BankAccountRefreshService>();

            services.AddScoped<IReminderDigestService, ReminderDigestService>();

            return services;
        }

        private void AddAuth()
        {
            services.AddScoped<IUser, User>();

            AuthSettings authSettings = services.BuildServiceProvider().GetRequiredService<IOptions<AuthSettings>>().Value;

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
                    options.SaveTokens = true;
                    options.MapInboundClaims = false;

                    options.Scope.Clear();
                    options.Scope.Add("openid");
                    options.Scope.Add("profile");
                    options.Scope.Add("email");
                    options.Scope.Add("offline_access");
                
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

            services.Configure<PrivatAutoclientSettings>(configuration.GetSection(nameof(PrivatAutoclientSettings)));

            services.Configure<MonobankPersonalSettings>(configuration.GetSection(nameof(MonobankPersonalSettings)));

            services.Configure<OwnTransferSettings>(configuration.GetSection(nameof(OwnTransferSettings)));

            services.Configure<SoftDeleteSettings>(configuration.GetSection(nameof(SoftDeleteSettings)));

            services.AddOptions<StatementMailSettings>()
                .Bind(configuration.GetSection(nameof(StatementMailSettings)))
                .PostConfigure<IOptions<SmtpSettings>>((statementMail, smtp) => statementMail.FillMissingFrom(smtp.Value));

            services.Configure<ProxySettings>(configuration.GetSection(nameof(ProxySettings)));

            services.Configure<RateLimitSettings>(configuration.GetSection(nameof(RateLimitSettings)));

            return services;
        }
    }
}
