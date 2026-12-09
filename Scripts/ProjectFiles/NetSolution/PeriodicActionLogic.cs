#region Using directives
using UAManagedCore;
using FTOptix.CoreBase;
using FTOptix.NetLogic;
#endregion

public class PeriodicActionLogic : BaseNetLogic
{
    public override void Start()
    {
        duration = LogicObject.GetVariable("Period");
        if (duration == null)
            throw new CoreConfigurationException("Unable to find Period variable");

        enabledVariable = LogicObject.GetVariable("Enabled");
        if (enabledVariable == null)
            throw new CoreConfigurationException("Unable to find Enabled variable");

        actionMethodInvocation = LogicObject.Get("Action") as MethodInvocation;
        if (actionMethodInvocation == null)
            throw new CoreConfigurationException("Unable to find Action method invocation object");

        enabledVariable.VariableChange += EnabledVariable_VariableChange;
        actionTask = new PeriodicTask(PeriodicMethodInvocation, duration.Value, LogicObject);

        if (enabledVariable.Value)
            actionTask.Start();
    }

    public override void Stop()
    {
        enabledVariable.VariableChange -= EnabledVariable_VariableChange;
    }

    /// <summary>
    /// This method handles variable changes by stopping or restarting a periodic task based on the new value.
    /// If the new value is false, it stops the periodic task; otherwise, it restarts it.
    /// </summary>
    /// <param name="sender">The source object triggering the event.</param>
    /// <param name="e">Event arguments containing the current state and previous state of the variable.</param>
    private void EnabledVariable_VariableChange(object sender, VariableChangeEventArgs e)
    {
        if (!e.NewValue)
            StopPeriodicTask();
        else
            RestartPeriodicTask();
    }

    /// <summary>
    /// This method stops the periodic task by disposing it if it exists and setting it to null.
    /// </summary>
    /// <remarks>
    /// It ensures that resources are released properly when the task is no longer needed.
    /// </remarks>
    private void StopPeriodicTask()
    {
        actionTask?.Dispose();
        actionTask = null;
    }

    /// <summary>
    /// This method restarts the periodic task by stopping it and then starting it again with the same parameters.
    /// <example>
    /// For example:
    /// <code>
    /// RestartPeriodicTask();
    /// </code>
    /// will reset the periodic task's state to its initial condition.
    /// </example>
    /// </summary>
    /// <remarks>
    /// The periodic task will be restarted using the original invocation method, the current duration, and the specified logic object.
    /// </remarks>
    private void RestartPeriodicTask()
    {
        StopPeriodicTask();
        actionTask = new PeriodicTask(PeriodicMethodInvocation, duration.Value, LogicObject);
        actionTask.Start();
    }

    /// <summary>
    /// This method invokes another method periodically.
    /// <example>
    /// For example:
    /// <code>
    /// PeriodicMethodInvocation();
    /// </code>
    /// will invoke the actionMethodInvocation every time it's called.
    /// </example>
    /// </summary>
    /// <remarks>
    /// The periodic invocation can be useful for tasks that need to run at regular intervals without requiring manual intervention.
    /// </remarks>
    private void PeriodicMethodInvocation()
    {
        actionMethodInvocation.Invoke();
    }

    private PeriodicTask actionTask;
    private IUAVariable duration;
    private IUAVariable enabledVariable;
    private MethodInvocation actionMethodInvocation;
}
