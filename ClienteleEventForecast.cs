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

/// <summary>
/// Remembers which events already ran their add-customer action today. The
/// action runs once when the shutter is opened, so afterwards the morning
/// forecast must not keep promising a customer that has already arrived.
/// </summary>
[HarmonyPatch(typeof(StoreClientManager), "HandleClientFromEvent", new Type[] { })]
internal static class ClienteleEventHandledPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        PatchGuard.Safe("clientele event handling", () => ClienteleEventForecast.MarkHandledToday());
    }
}

internal static class ClienteleEventForecast
{
    private static readonly Dictionary<string, int> handledDays =
        new Dictionary<string, int>(StringComparer.Ordinal);

    internal static void MarkHandledToday()
    {
        if (StoreStation.Instance == null || StoreStation.Instance.storeEventManager == null)
        {
            return;
        }

        int day = StoreStation.Instance.dayCounter;
        foreach (StoreEvent storeEvent in StoreStation.Instance.storeEventManager.GetActiveEvents())
        {
            if (storeEvent != null && !string.IsNullOrEmpty(storeEvent.addClientFromEventActionId))
            {
                handledDays[storeEvent.identifier] = day;
            }
        }
    }

    internal static void Apply(ClienteleUIManager manager)
    {
        if (!ModEntry.Enabled || !Settings.ClienteleEvents ||
            manager == null || manager.panel == null ||
            !manager.panel.activeSelf || manager.normalCustomerTMP == null ||
            !PlayerStore.HasInstance || PlayerStore.Instance.storeClientManager == null)
        {
            return;
        }

        // Customers that event actions already put in today's queue. These are
        // the concrete names the player will meet at the counter.
        List<StoreClient> stack = PlayerStore.Instance.storeClientManager.clientStack;
        StringBuilder eventLines = new StringBuilder();
        HashSet<string> covered = new HashSet<string>(StringComparer.Ordinal);
        if (stack != null)
        {
            foreach (StoreClient client in stack)
            {
                if (client == null || string.IsNullOrEmpty(client.eventSourceId))
                {
                    continue;
                }

                covered.Add(client.eventSourceId);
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
        }

        // Before the shutter is opened the event customers are not queued yet,
        // so list the active events that will add one, with the affected types.
        // Skip events whose action already ran today.
        if (StoreStation.Instance != null && StoreStation.Instance.storeEventManager != null)
        {
            int today = StoreStation.Instance.dayCounter;
            foreach (StoreEvent storeEvent in StoreStation.Instance.storeEventManager.GetActiveEvents())
            {
                if (storeEvent == null
                    || string.IsNullOrEmpty(storeEvent.addClientFromEventActionId)
                    || covered.Contains(storeEvent.identifier)
                    || !StoreEventActionDict.actions.ContainsKey(storeEvent.addClientFromEventActionId)
                    || (handledDays.TryGetValue(storeEvent.identifier, out int handledDay) && handledDay == today))
                {
                    continue;
                }

                string eventName = storeEvent.GetDisplayName();
                if (string.IsNullOrEmpty(eventName))
                {
                    eventName = storeEvent.identifier;
                }

                string types = DemandTypes(storeEvent);
                string role = DemandRole(storeEvent);
                string line = "- " + eventName;
                line += types.Length > 0
                    ? " (" + role + ": " + types + ")"
                    : " (" + role + ")";
                eventLines.Append(line).Append('\n');
            }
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

            string display = TypeDisplay(tag);
            if (display.Length > 0 && !names.Contains(display))
            {
                names.Add(display);
            }
        }

        return string.Join(", ", names.ToArray());
    }

    private static string DemandTypes(StoreEvent storeEvent)
    {
        if (storeEvent.negociationDatas == null || storeEvent.negociationDatas.Count == 0)
        {
            return "";
        }

        List<string> names = new List<string>();
        foreach (NegociationData data in storeEvent.negociationDatas)
        {
            if (data == null || string.IsNullOrEmpty(data.itemType) || data.value == 0)
            {
                continue;
            }

            string display = TypeDisplay(data.itemType);
            if (display.Length > 0 && !names.Contains(display))
            {
                names.Add(display);
            }
        }

        if (names.Count > 3)
        {
            names.RemoveRange(3, names.Count - 3);
            names.Add("...");
        }

        return string.Join(", ", names.ToArray());
    }

    private static string DemandRole(StoreEvent storeEvent)
    {
        bool shortage = false;
        bool surplus = false;
        if (storeEvent.negociationDatas != null)
        {
            foreach (NegociationData data in storeEvent.negociationDatas)
            {
                if (data == null || data.value == 0)
                {
                    continue;
                }

                if (data.value > 0)
                {
                    shortage = true;
                }
                else
                {
                    surplus = true;
                }
            }
        }

        if (shortage && !surplus)
        {
            // Positive market effect = shortage, so the event sends a buyer.
            return "event buyer";
        }

        if (surplus && !shortage)
        {
            // Negative market effect = surplus, so the event sends a seller.
            return "event seller";
        }

        return "event customer";
    }

    private static string TypeDisplay(string type)
    {
        try
        {
            return TypeHelper.GetTypeDisplayName(type) ?? "";
        }
        catch
        {
            return "";
        }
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
