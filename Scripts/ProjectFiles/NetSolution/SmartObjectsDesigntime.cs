using Cca.So.Optix;
using FTOptix.NetLogic;
using System;
using System.Reflection;
using UAManagedCore;

public class SmartObjectsDesigntime : BaseNetLogic
{
    /// <summary>
    /// Reads Smart Objects models into the current project context.
    /// </summary>
    [ExportMethod]
    public void ReadModels()
    {
        try
        {
            SoAdsApp.ReadModels(Owner);
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().DeclaringType.FullName, $"{MethodBase.GetCurrentMethod().Name}: {Owner.BrowseName} {ex.Message}");
        }
    }

    /// <summary>
    /// Imports Smart Objects into the current project.
    /// </summary>
    [ExportMethod]
    public void ImportSmartObjects()
    {
        try
        {
            SoAdsApp.ImportSmartObjects(Owner);
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().DeclaringType.FullName, $"{MethodBase.GetCurrentMethod().Name}: {Owner.BrowseName} {ex.Message}");
        }
    }
}
