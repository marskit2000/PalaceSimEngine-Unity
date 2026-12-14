using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace GameEngine.VisualGui
{
    public sealed class LevelUpRequest
    {
        public string RetainerId { get; set; }
        public int Count { get; set; } = 1;
    }

    public sealed class AssignAcademyRequest
    {
        public int SlotIndex { get; set; }
        public string RetainerId { get; set; }
    }

    public sealed class AdvanceTimeRequest
    {
        public long Seconds { get; set; }
        public bool SimulateOfflineReload { get; set; }
    }

    public sealed class ImportSaveRequest
    {
        public string Json { get; set; }
        public bool ProcessOffline { get; set; }
    }

    public sealed class GachaPullRequest
    {
        public string BannerId { get; set; }
        public int Count { get; set; } = 1;
        public string PaymentMode { get; set; } = "AutoTicketsFirst";
    }

    public static class Program
    {
        public static void Main(string[] args)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
            builder.Services.AddSingleton<VisualGuiHost>();

            WebApplication app = builder.Build();
            app.UseDefaultFiles();
            app.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = ctx =>
                {
                    ctx.Context.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                    ctx.Context.Response.Headers["Pragma"] = "no-cache";
                    ctx.Context.Response.Headers["Expires"] = "0";
                }
            });

            app.MapGet("/api/state", (VisualGuiHost host) => Results.Ok(host.GetSnapshot()));

            app.MapPost("/api/levy/{type}", (string type, VisualGuiHost host) => Results.Ok(host.CollectLevy(type)));
            app.MapPost("/api/levy/all", (VisualGuiHost host) => Results.Ok(host.CollectAllLevies()));

            app.MapPost("/api/retainers/levelup", (LevelUpRequest req, VisualGuiHost host) =>
                Results.Ok(host.LevelUpRetainer(req.RetainerId, req.Count)));

            app.MapPost("/api/campaign/challenge", (VisualGuiHost host) => Results.Ok(host.ChallengeCampaignStage()));

            app.MapPost("/api/consorts/visit", (VisualGuiHost host) => Results.Ok(host.PerformVisit()));
            app.MapPost("/api/consorts/summon", (VisualGuiHost host) => Results.Ok(host.RandomSummon()));

            app.MapPost("/api/heirs/nurture/{id}", (string id, VisualGuiHost host) => Results.Ok(host.NurtureHeir(id)));
            app.MapPost("/api/heirs/nurture-all", (VisualGuiHost host) => Results.Ok(host.NurtureAllReadyHeirs()));

            app.MapPost("/api/academy/assign", (AssignAcademyRequest req, VisualGuiHost host) =>
                Results.Ok(host.AssignAcademy(req.SlotIndex, req.RetainerId)));
            app.MapPost("/api/academy/collect", (VisualGuiHost host) => Results.Ok(host.CollectAcademy()));

            app.MapPost("/api/gacha/pull", (GachaPullRequest req, VisualGuiHost host) =>
                Results.Ok(host.PullGacha(req.BannerId, req.Count, req.PaymentMode)));
            app.MapPost("/api/retainers/breakthrough/{id}", (string id, VisualGuiHost host) =>
                Results.Ok(host.BreakthroughRetainer(id)));
            app.MapPost("/api/retainers/recruit-shards/{id}", (string id, VisualGuiHost host) =>
                Results.Ok(host.UnlockRetainerFromShards(id)));
            app.MapPost("/api/consorts/breakthrough/{id}", (string id, VisualGuiHost host) =>
                Results.Ok(host.BreakthroughConsort(id)));
            app.MapPost("/api/consorts/recruit-shards/{id}", (string id, VisualGuiHost host) =>
                Results.Ok(host.UnlockConsortFromShards(id)));

            app.MapPost("/api/time/advance", (AdvanceTimeRequest req, VisualGuiHost host) =>
                Results.Ok(host.AdvanceTime(req.Seconds, req.SimulateOfflineReload)));
            app.MapGet("/api/save/export", (VisualGuiHost host) => Results.Ok(new { json = host.ExportSaveJson() }));
            app.MapPost("/api/save/import", (ImportSaveRequest req, VisualGuiHost host) =>
                Results.Ok(host.ImportSaveJson(req.Json, req.ProcessOffline)));
            app.MapPost("/api/game/reset", (VisualGuiHost host) => Results.Ok(host.ResetGame()));

            string url = Environment.GetEnvironmentVariable("PALACE_VISUAL_GUI_URL") ?? "http://127.0.0.1:5055";
            Console.WriteLine($"PalaceSimEngine Visual GUI running at {url}");
            app.Run(url);
        }
    }
}
