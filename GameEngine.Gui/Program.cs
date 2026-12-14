using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace GameEngine.Gui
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
            builder.Services.AddSingleton<GuiSessionHost>();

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

            // Read state snapshot
            app.MapGet("/api/state", (GuiSessionHost host) => Results.Ok(host.GetSnapshot()));

            // Levy actions
            app.MapPost("/api/levy/{type}", (string type, GuiSessionHost host) => Results.Ok(host.CollectLevy(type)));
            app.MapPost("/api/levy/all", (GuiSessionHost host) => Results.Ok(host.CollectAllLevies()));

            // Retainer actions
            app.MapPost("/api/retainers/levelup", (LevelUpRequest req, GuiSessionHost host) =>
                Results.Ok(host.LevelUpRetainer(req.RetainerId, req.Count)));

            // Campaign actions
            app.MapPost("/api/campaign/challenge", (GuiSessionHost host) => Results.Ok(host.ChallengeCampaignStage()));

            // Consort actions
            app.MapPost("/api/consorts/visit", (GuiSessionHost host) => Results.Ok(host.PerformVisit()));
            app.MapPost("/api/consorts/summon", (GuiSessionHost host) => Results.Ok(host.RandomSummon()));

            // Heir actions
            app.MapPost("/api/heirs/nurture/{id}", (string id, GuiSessionHost host) => Results.Ok(host.NurtureHeir(id)));
            app.MapPost("/api/heirs/nurture-all", (GuiSessionHost host) => Results.Ok(host.NurtureAllReadyHeirs()));

            // Academy actions
            app.MapPost("/api/academy/assign", (AssignAcademyRequest req, GuiSessionHost host) =>
                Results.Ok(host.AssignAcademy(req.SlotIndex, req.RetainerId)));
            app.MapPost("/api/academy/collect", (GuiSessionHost host) => Results.Ok(host.CollectAcademy()));

            // Gacha & Star Breakthrough actions
            app.MapPost("/api/gacha/pull", (GachaPullRequest req, GuiSessionHost host) =>
                Results.Ok(host.PullGacha(req.BannerId, req.Count, req.PaymentMode)));
            app.MapPost("/api/retainers/breakthrough/{id}", (string id, GuiSessionHost host) =>
                Results.Ok(host.BreakthroughRetainer(id)));
            app.MapPost("/api/retainers/recruit-shards/{id}", (string id, GuiSessionHost host) =>
                Results.Ok(host.UnlockRetainerFromShards(id)));
            app.MapPost("/api/consorts/breakthrough/{id}", (string id, GuiSessionHost host) =>
                Results.Ok(host.BreakthroughConsort(id)));
            app.MapPost("/api/consorts/recruit-shards/{id}", (string id, GuiSessionHost host) =>
                Results.Ok(host.UnlockConsortFromShards(id)));

            // Debug / Time-travel / Save & Load actions
            app.MapPost("/api/time/advance", (AdvanceTimeRequest req, GuiSessionHost host) =>
                Results.Ok(host.AdvanceTime(req.Seconds, req.SimulateOfflineReload)));
            app.MapGet("/api/save/export", (GuiSessionHost host) => Results.Ok(new { json = host.ExportSaveJson() }));
            app.MapPost("/api/save/import", (ImportSaveRequest req, GuiSessionHost host) =>
                Results.Ok(host.ImportSaveJson(req.Json, req.ProcessOffline)));
            app.MapPost("/api/game/reset", (GuiSessionHost host) => Results.Ok(host.ResetGame()));

            string url = Environment.GetEnvironmentVariable("PALACE_GUI_URL") ?? "http://127.0.0.1:5050";
            Console.WriteLine($"PalaceSimEngine Test GUI running at {url}");
            app.Run(url);
        }
    }
}
