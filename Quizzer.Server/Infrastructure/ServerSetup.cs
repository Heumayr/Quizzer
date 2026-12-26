using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Quizzer.Server.Auth;
using Quizzer.Server.Media;
using Quizzer.Server.Statistics;
using Quizzer.Server.Sync;
using System.Threading.RateLimiting;

namespace Quizzer.Server.Infrastructure
{
    public static class ServerSetup
    {
        public const string AuthRateLimit = "auth";

        /// <summary>Die Einreichseite für Freunde (M51): anonym, deshalb eigene Bremse je Adresse.</summary>
        public const string EinreichRateLimit = "einreichen";

        public const string AdminPolicy = "admin";

        /// <summary>Nur angemeldet, ohne TOTP-Pflicht - allein fuer die Einrichtung (M36 A5).</summary>
        public const string TotpSetupPolicy = "totp-setup";

        /// <summary>Die Uhr der Zwei-Faktor-Pruefung; Tests ersetzen sie, ohne die Ausweise zu verschieben.</summary>
        public const string TotpClockKey = "totp-clock";

        public static void ConfigureServices(WebApplicationBuilder builder)
        {
            var services = builder.Services;

            services.Configure<ServerOptions>(builder.Configuration.GetSection(ServerOptions.Section));
            services.AddSingleton(TimeProvider.System);
            services.AddKeyedSingleton(TotpClockKey, TimeProvider.System);
            services.AddSingleton<TokenService>();
            services.AddSingleton<TotpSecretProtector>();
            services.AddSingleton<TwoFactorService>();
            services.AddSingleton<AccountService>();
            services.AddSingleton<SnapshotService>();
            services.AddSingleton<PushService>();
            services.AddSingleton<DataEpochGate>();
            services.AddSingleton<DataResetService>();
            services.AddSingleton<MediaService>();
            services.AddSingleton<StatisticsService>();
            services.AddSingleton<Updates.ClientPackageStore>();
            services.AddSingleton<Einreichung.EinreichungSpeicher>();

            // M31: KI-Entwürfe. Die Fabrik ist austauschbar, damit Tests ohne echte KI laufen.
            services.AddHttpClient(nameof(Ki.OpenAiModell), c => c.Timeout = TimeSpan.FromMinutes(5));
            services.AddSingleton<Ki.KiSpeicher>();
            services.AddSingleton<Ki.IKiModellFabrik, Ki.KiModellFabrik>();
            services.AddSingleton<Func<Logic.Ki.LinkAbruf>>(_ => () => new Logic.Ki.LinkAbruf());
            services.AddSingleton<Ki.KiDienst>();

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

            // Die Ausweisparameter haengen am Signierschluessel aus den Optionen - deshalb hier
            // und nicht im AddJwtBearer-Rumpf, der vor dem Aufbau der Dienste laeuft.
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<TokenService, AccountService>((jwt, tokens, accounts) =>
                {
                    jwt.MapInboundClaims = false;
                    jwt.TokenValidationParameters = tokens.ValidationParameters();
                    jwt.Events = new JwtBearerEvents
                    {
                        // Ein gesperrtes Konto verliert seinen Zugang sofort, nicht erst, wenn der
                        // Ausweis ablaeuft.
                        OnTokenValidated = async context =>
                        {
                            var account = CurrentAccount.From(context.Principal!);
                            var totp = CurrentAccount.HasTotp(context.Principal!);
                            if (!await accounts.IsActiveAsync(account.AccountId, account.Role, totp, context.HttpContext.RequestAborted))
                                context.Fail("Konto gesperrt, Rolle oder Zwei-Faktor-Stand geändert.");
                        },
                    };
                });

            Web.WebAnmeldung.ConfigureServices(services);

            var totpForAdmin = new TotpForAdminRequirement();
            var signedIn = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(totpForAdmin).Build();
            services.AddSingleton<IAuthorizationMiddlewareResultHandler, TotpForbiddenResultHandler>();

            services.AddAuthorizationBuilder()
                // Deny by default: jeder Endpunkt ohne ausdrueckliches AllowAnonymous braucht einen
                // gueltigen Ausweis (standards-sicherheit A01) - und als Admin eingerichtetes TOTP.
                // Dasselbe fuer ein RequireAuthorization() ohne Namen.
                .SetFallbackPolicy(signedIn)
                .SetDefaultPolicy(signedIn)
                .AddPolicy(AdminPolicy, p => p.RequireAuthenticatedUser().RequireRole(nameof(DataModels.Enumerations.AccountRole.Admin)).AddRequirements(totpForAdmin))
                .AddPolicy(TotpSetupPolicy, p => p.RequireAuthenticatedUser());

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = (context, _) => Web.WebSeiten.ZuVieleAnfragenAsync(context.HttpContext);
                options.AddPolicy(AuthRateLimit, http => JeAdresse(http, builder.Configuration.GetValue("Quizzer:AuthRequestsPerMinute", 10)));
                options.AddPolicy(EinreichRateLimit, http => JeAdresse(http, builder.Configuration.GetValue("Quizzer:EinreichRequestsPerMinute", 30)));
            });

            // EnableForHttps: im Betrieb kommt die Anfrage ueber Caddy als https an (X-Forwarded-Proto).
            services.AddResponseCompression(o => o.EnableForHttps = true);

            services.AddProblemDetails();
            services.ConfigureHttpJsonOptions(o =>
            {
                o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
            });
            services.AddHsts(o => o.MaxAge = TimeSpan.FromDays(180));

            var proxyNetworks = ParseProxyNetworks(
                builder.Configuration.GetValue<string>($"{ServerOptions.Section}:{nameof(ServerOptions.TrustedProxyNetworks)}"));

            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

                // Nur die ausdruecklich genannten Netze, nicht die Vorgabe "Loopback" - und nur
                // ein Sprung: Caddy ersetzt den Kopf, statt fremde Eintraege durchzureichen.
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
                o.ForwardLimit = 1;

                foreach (var network in proxyNetworks)
                    o.KnownIPNetworks.Add(network);
            });
        }

        private static RateLimitPartition<string> JeAdresse(HttpContext http, int jeMinute)
            => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unbekannt",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = jeMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });

        /// <summary>
        /// Liest die vertrauten Proxy-Netze. Ein unlesbarer Eintrag bricht den Start ab - ein
        /// still uebergangener Tippfehler liesse die Anmeldebremse unbemerkt fuer alle gemeinsam
        /// greifen.
        /// </summary>
        internal static IReadOnlyList<System.Net.IPNetwork> ParseProxyNetworks(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return [];

            var result = new List<System.Net.IPNetwork>();

            foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!System.Net.IPNetwork.TryParse(part, out var network))
                    throw new InvalidOperationException(
                        $"Quizzer:TrustedProxyNetworks: '{part}' ist kein Netz in CIDR-Schreibweise (etwa 172.30.77.0/24).");

                result.Add(network);
            }

            return result;
        }

        public static void ConfigurePipeline(WebApplication app)
        {
            // Zuerst: Bremse, HSTS und Protokoll sollen die Adresse des Telefons bzw. Rechners
            // sehen, nicht die des Proxys. Ohne vertraute Netze bleibt die Liste leer und nichts
            // wird uebernommen.
            app.UseForwardedHeaders();

            if (!app.Environment.IsDevelopment())
                app.UseHsts();

            // AP17: nur der Snapshot. Er traegt keine Anmeldegeheimnisse - Antworten mit Ausweisen bleiben unkomprimiert (BREACH),
            // Medien sind es schon.
            app.UseWhen(http => http.Request.Path.Equals("/api/v1/sync/snapshot", StringComparison.OrdinalIgnoreCase),
                zweig => zweig.UseResponseCompression());

            app.UseExceptionHandler();
            app.UseClientFormatGate();
            app.UseRateLimiter();
            app.UseAuthentication();
            app.UseAuthorization();

            app.Use(async (context, next) =>
            {
                // Antworten mit Ausweisen oder Daten gehoeren in keinen Zwischenspeicher.
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                await next();
            });
        }
    }
}
