using Cca.So.Optix;
using FTOptix.HMIProject;
using FTOptix.NetLogic;

public class SmartObjectsRuntime : BaseNetLogic
{
#nullable enable

    public override void Start()
    {
        Project.Current.OnProjectLoaded += Current_OnProjectLoaded;
    }

    public override void Stop()
    {
        Project.Current.OnProjectLoaded -= Current_OnProjectLoaded;

        if (runtimeBase is { })
        {
            runtimeBase.Stop();
            runtimeBase?.Dispose();
            runtimeBase = null;
        }
    }

    /// <summary>
    /// This method initializes the runtime base object with the provided sender and event data.
    /// </summary>
    /// <param name="sender">The sender object of the event.</param>
    /// <param name="e">The event data containing project loaded information.</param>
    private void Current_OnProjectLoaded(object? sender, ProjectLoadedEvent e)
    {
        runtimeBase = new SoAdsApp(Owner.Parent, LogicObject.Context.Sessions.CurrentSessionHandler);
    }

    private SoAdsApp? runtimeBase;

#nullable restore
}
