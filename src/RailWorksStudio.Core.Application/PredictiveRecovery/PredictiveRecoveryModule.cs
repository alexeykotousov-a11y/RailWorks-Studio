using System;

namespace RailWorksStudio.Core.Application.PredictiveRecovery;

/// <summary>
/// Lightweight module registry used by the current application architecture.
/// It avoids introducing a new DI package while providing one stable service instance.
/// </summary>
public static class PredictiveRecoveryModule
{
    private static readonly object SyncRoot = new();
    private static IPredictiveRecoveryService _service = new PredictiveRecoveryFoundationService();

    public const string Version = "RC39.2.0";

    public static IPredictiveRecoveryService Service
    {
        get
        {
            lock (SyncRoot)
            {
                return _service;
            }
        }
    }

    public static void Register(IPredictiveRecoveryService service)
    {
        ArgumentNullException.ThrowIfNull(service);

        lock (SyncRoot)
        {
            _service = service;
        }
    }

    public static void RegisterFoundation() => Register(new PredictiveRecoveryFoundationService());
}
