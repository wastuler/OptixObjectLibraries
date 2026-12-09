#region Using directives
using System;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
using FTOptix.NetLogic;
using FTOptix.OPCUAServer;
using FTOptix.UI;
using FTOptix.Alarm;
using FTOptix.HMIProject;
using FTOptix.NativeUI;
using FTOptix.CoreBase;
using System.Collections.Generic;
#endregion

public class NonExclusiveDeviationAlarmWithEmailNotificationLogic : BaseNetLogic, IUAEventObserver
{
    public override void Start()
    {
        alarmObject = (AlarmController)Owner;
        previousActiveState = GetInitialActiveState();
        eventRegistration = alarmObject.RegisterUAEventObserver(this, OpcUa.ObjectTypes.AlarmConditionType);

        ReadAlarmProperties();
    }

    /// <summary>
    /// Reads alarm properties related to an email notification.
    /// If no email variable is found for the specified user node,
    /// it logs an error and returns without setting the email address.
    /// It also checks that the email address is not empty before proceeding.
    /// </summary>
    /// <remarks>
    /// The method retrieves the 'Email' property from the specified user node using the GetAlarmProperty method.
    /// If the email variable cannot be retrieved or is empty, it logs an error message and exits.
    /// Otherwise, it sets the email variable to the retrieved value.
    /// </remarks>
    private void ReadAlarmProperties()
    {
        emailUserNode = GetAlarmProperty("EmailUser");
        if (emailUserNode == null)
            return;

        var emailVariable = emailUserNode.GetVariable("Email");
        if (emailVariable == null)
        {
            Log.Error("NonExclusiveDeviationAlarmWithEmailNotificationLogic", $"Could not find Email variable of {emailUserNode.BrowseName} user");
            return;
        }

        email = emailVariable.Value;
        if (string.IsNullOrEmpty(email))
        {
            Log.Error("NonExclusiveDeviationAlarmWithEmailNotificationLogic", $"Email variable property missing in user {Log.Node(emailUserNode)} set in {Log.Node(alarmObject)}");
            return;
        }
    }

    public override void Stop()
    {
        eventRegistration?.Dispose();
    }

    /// <summary>
    /// This method processes an event by checking the active state of an alarm controller node,
    /// reading alarm properties, constructing an email body based on the event arguments, and sending it.
    /// </summary>
    /// <param name="eventNotifier">The object that notifies about the event.</param>
    /// <param name="eventType">The type of the event.</param>
    /// <param name="args">A list containing additional information for the event.</param>
    /// <param name="senderId">The identifier of the sender.</param>
    public void OnEvent(IUAObject eventNotifier, IUAObjectType eventType, IReadOnlyList<object> args, ulong senderId)
    {
        var eventArguments = eventType.EventArguments;
        var currentActiveState = (bool)eventArguments.GetFieldValue(args, "ActiveState/Id");
        var alarmNode = InformationModel.Get<AlarmController>(eventNotifier.NodeId);

        if (!IsAlarmTransitioningFromInactiveState(currentActiveState))
            return;

        ReadAlarmProperties();
        var alarmMessage = ConstructAlarmEmailBody(eventArguments, args, alarmNode);
        SendAlarmEmail(alarmNode.BrowseName, alarmMessage);
    }

    /// <summary>
    /// Retrieves the initial active state from the retained alarms node.
    /// If no retained alarm is found, returns false.
    /// Otherwise, it checks the 'ActiveState/Id' variable and returns its value.
    /// </summary>
    /// <returns>
    /// True if an active state is found, otherwise false.
    /// </returns>
    /// <remarks>
    /// Assumes that 'InformationModel.Get', 'Find', and 'GetVariable' are valid operations on the specified object model.
    /// </remarks>
    private bool GetInitialActiveState()
    {
        var retainedAlarmsNode = InformationModel.Get(FTOptix.Alarm.Objects.RetainedAlarms);

        var retainedAlarm = retainedAlarmsNode.Find(alarmObject.BrowseName);
        if (retainedAlarm == null)
            return false;

        return retainedAlarm.GetVariable("ActiveState/Id").Value;
    }

    /// <summary>
    /// Determines whether the alarm state has transitioned from inactive to active.
    /// If it has, the method updates the previousActiveState flag and returns true.
    /// Otherwise, it sets the previousActiveState flag to the current state and returns false.
    /// </summary>
    /// <param name="currentActiveState">The current state of the alarm.</param>
    /// <returns>
    /// A boolean indicating whether the transition occurred or not.
    /// </returns>
    /// <remarks>
    /// The previousActiveState flag is used to track the alarm's last known state before this call.
    /// It helps in maintaining the sequence of states during transitions.
    /// </remarks>
    private bool IsAlarmTransitioningFromInactiveState(bool currentActiveState)
    {
        if (!previousActiveState && currentActiveState)
        {
            previousActiveState = currentActiveState;
            return true;
        }

        previousActiveState = currentActiveState;
        return false;
    }

    /// <summary>
    /// This method constructs an email body for an alarm based on provided arguments and alarm controller information.
    /// </summary>
    /// <param name="eventArguments">An instance containing fields related to the event arguments.</param>
    /// <param name="args">A list of objects representing field names from the event arguments.</param>
    /// <param name="alarmcontroller">An object representing the alarm controller details.</param>
    /// <returns>A string containing the constructed alarm message.</returns>
    private string ConstructAlarmEmailBody(IEventArguments eventArguments, IReadOnlyList<object> args, AlarmController alarmcontroller)
    {
        var alarmTimestamp = ((DateTime)eventArguments.GetFieldValue(args, "Time")).ToString("O");
        var alarmAckedState = eventArguments.GetFieldValue(args, "AckedState/Id").ToString();
        var alarmConfirmedState = eventArguments.GetFieldValue(args, "ConfirmedState/Id").ToString();

        var alarmMessage = $"Alarm name: {alarmcontroller.BrowseName}\n" +
            $"Message: {alarmcontroller.Message}\n" +
            $"Timestamp: {alarmTimestamp}\n" +
            $"Acked: {alarmAckedState}\n" +
            $"Confirmed: {alarmConfirmedState}";

        return alarmMessage;
    }

    /// <summary>
    /// This method sends an email notification based on the provided alarm details.
    /// <example>
    /// For example:
    /// <code>
    /// SendAlarmEmail("browseName", "alarmMessage");
    /// </code>
    /// will send an email with the specified browse name and message.
    /// </example>
    /// </summary>
    /// <param name="alarmBrowseName">The browse name for the alarm.</param>
    /// <param name="alarmMessage">The message content for the alarm.</param>
    private void SendAlarmEmail(string alarmBrowseName, string alarmMessage)
    {
        var emailSender = GetAlarmProperty("EmailSender") as NetLogicObject;
        if (emailSender == null)
        {
            Log.Error("NonExclusiveDeviationAlarmWithEmailNotificationLogic", "Could not send email: Invalid or missing EmailSender NetLogic");
            return;
        }

        Log.Info("NonExclusiveDeviationAlarmWithEmailNotificationLogic", $"Sending email to {email}");
        var args = new string[] { email, alarmBrowseName, alarmMessage };
        emailSender.ExecuteMethod("SendEmail", args);
    }

    /// <summary>
    /// Retrieves an alarm property from the specified object and validates its existence and type.
    /// If any validation fails, it logs an error message and returns null.
    /// Otherwise, it returns the resolved node representing the alarm property.
    /// </summary>
    /// <param name="propertyName">The name of the alarm property to retrieve.</param>
    /// <returns>The resolved node representing the alarm property, or null if any validation fails.</returns>
    /// <remarks>
    /// Validates that the property exists, has a non-empty value, and can be resolved into a valid node.
    /// Logs errors if any conditions are not met.
    /// </remarks>
    private IUANode GetAlarmProperty(string propertyName)
    {
        var property = alarmObject.GetVariable(propertyName);
        if (property == null)
        {
            Log.Error("NonExclusiveDeviationAlarmWithEmailNotificationLogic", $"Alarm property {propertyName} could not be found");
            return null;
        }

        var propertyValue = (NodeId)property.Value;
        if (propertyValue == NodeId.Empty || propertyValue == null)
        {
            Log.Error("NonExclusiveDeviationAlarmWithEmailNotificationLogic", $"Invalid or missing value for alarm property {propertyName}");
            return null;
        }

        var pointedNode = InformationModel.Get(propertyValue);
        if (pointedNode == null)
        {
            Log.Error("NonExclusiveDeviationAlarmWithEmailNotificationLogic", $"Could not resolve alarm property {propertyName}");
            return null;
        }

        return pointedNode;
    }

    private string email;
    private bool previousActiveState;

    private IEventRegistration eventRegistration;
    private IUANode emailUserNode;
    private IUAObject alarmObject;
}
