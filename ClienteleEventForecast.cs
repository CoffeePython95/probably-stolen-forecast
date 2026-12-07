using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;

namespace ProductionForecast;

/// <summary>
/// Adds current event customers to the Clientele panel's expected-buyer
/// forecast. Event clients are queued by StoreClientManager.GenerateClient
/// (HandleClientFromEvent), e.g. a Farmer seed buyer during a seed shortage or
/// a Pharmacist during a medical-supplies shortage.
/// </summary>
[HarmonyPatch(typeof(ClienteleUIManager), "RefreshUI", new Type[] { })]
internal static class ClienteleEventRefreshPatch
{
    [HarmonyPostfix]
    private static void Postfix(ClienteleUIManager __instance)
    {
        PatchGuard.Safe("clientele event buyers", () => ClienteleEventForecast.Apply(__instance));
    }
}

internal static class ClienteleEventForecast
{
    internal static void Apply(ClienteleUIManager manager)
    {
        if (!ModEntry.Enabled || !Settings.ClienteleEvents ||
            manager == null || manager.panel == null ||
            !manager.panel.activeSelf || manager.normalCustomerTMP == null ||
            !PlayerStore.HasInstance || PlayerStore.Instance.storeClientManager == null)
        {
            return;
        }

        List<StoreClient> stack = PlayerStore.Instance.storeClientManager.clientStack;
        if (stack == null || stack.Count == 0)
        {
            return;
        }

        StringBuilder eventLines = new StringBuilder();
        foreach (StoreClient client in stack)
        {
            if (client == null || string.IsNullOrEmpty(client.eventSourceId))
            {
                continue;
            }

            string name = string.IsNullOrEmpty(client.displayName)
                ? client.identifier
                : client.displayName;
            string types = BuyingTypes(client);
            string line = "- " + name;
            if (types.Length > 0)
            {
                line += " (" + types + ")";
            }
            else if (!client.IsClientBuying())
            {
                line += " (seller)";
            }

            string eventName = EventName(client.eventSourceId);
            line += string.IsNullOrEmpty(eventName)
                ? " (event)"
                : " (event: " + eventName + ")";
            eventLines.Append(line).Append('\n');
        }

        if (eventLines.Length == 0)
        {
            return;
        }

        string text = manager.normalCustomerTMP.text ?? "";
        StringBuilder builder = new StringBuilder(text.Length + eventLines.Length + 1);
        builder.Append(text);
        if (builder.Length > 0 && builder[builder.Length - 1] != '\n')
        {
            builder.Append('\n');
        }

        builder.Append(eventLines);
        manager.normalCustomerTMP.text = builder.ToString();
    }

    private static string BuyingTypes(StoreClient client)
    {
        if (client.clientBuyingTagList == null || client.clientBuyingTagList.Count == 0)
        {
            return "";
        }

        List<string> names = new List<string>();
        foreach (string tag in client.clientBuyingTagList)
        {
            if (string.IsNullOrEmpty(tag))
            {
                continue;
            }

            string display = TypeHelper.GetTypeDisplayName(tag);
            if (!string.IsNullOrEmpty(display) && !names.Contains(display))
            {
                names.Add(display);
            }
        }

        return string.Join(", ", names.ToArray());
    }

    private static string EventName(string sourceId)
    {
        try
        {
            return StoreStation.Instance?.storeEventManager?.GetActiveEvent(sourceId)?.GetDisplayName() ?? "";
        }
        catch
        {
            return "";
        }
    }
}
