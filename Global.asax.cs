using System;
using System.Web;
using System.Web.Http;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using OpenTelemetry;
using OpenTelemetry.Trace;
using OpenTelemetry.Resources;
using OpenTelemetry.Instrumentation.AspNet;
using OpenTelemetry.Instrumentation.SqlClient;
using System.Collections.Generic;

namespace old
{
    public class MvcApplication : HttpApplication
    {
        // Variabel ini harus statis dan dapat didispose (IDisposable)
        private static TracerProvider tracerProvider = null;

        protected void Application_Start()
        {
            // Ambil URL dari Environment Variable atau gunakan nilai default SigNoz OTLP gRPC (4317)
            var endpointUrl = Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT")
                              ?? "http://10.8.60.123:4317";

            tracerProvider = Sdk.CreateTracerProviderBuilder()
                .SetResourceBuilder(ResourceBuilder.CreateDefault()
                    .AddService("my-dotnet-mvc-app", serviceInstanceId: Environment.MachineName) // Tambahkan MachineName untuk identifikasi Node
                    .AddAttributes(new Dictionary<string, object>
                    {
                        { "deployment.environment", "production" },
                        { "host.name", Environment.MachineName }
                    }))

                // Instrumentasi Wajib untuk ASP.NET MVC (Full Framework)
                .AddAspNetInstrumentation()

                // Instrumentasi untuk panggilan HTTP keluar
                .AddHttpClientInstrumentation()

                // Instrumentasi untuk database SQL Server
                .AddSqlClientInstrumentation(options =>
                {
                    // Menonaktifkan Statement jika berisi informasi sensitif
                    options.SetDbStatementForText = true;
                    //options.EnableConnectionLevelAttributes = true;
                })

                // Exporter OTLP ke SigNoz Collector
                .AddOtlpExporter(options =>
                {
                    options.Endpoint = new Uri(endpointUrl);

                    // Catatan: Port 4317 defaultnya menggunakan gRPC. 
                    // Jika Anda ingin menggunakan HTTP/JSON, ganti port di endpointUrl menjadi 4318.
                })
                // Opsional: Untuk melihat traces di output debug/console
                // .AddConsoleExporter() 

                .Build();

            // Standard ASP.NET MVC setup
            AreaRegistration.RegisterAllAreas();
            GlobalConfiguration.Configure(WebApiConfig.Register);
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
        }

        /// <summary>
        /// Metode ini penting untuk memastikan semua traces dikirim (flushed)
        /// saat Application Pool dihentikan atau didaur ulang.
        /// </summary>
        protected void Application_End()
        {
            if (tracerProvider != null)
            {
                // Memastikan semua traces yang tersisa dikirimkan
                tracerProvider.ForceFlush();
                tracerProvider.Dispose();
            }
        }
    }
}