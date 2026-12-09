#region Using directives
using System;
using System.Collections.Generic;
using System.Linq;
using UAManagedCore;
using FTOptix.HMIProject;
using FTOptix.NetLogic;
using FTOptix.CoreBase;
using OpcUa = UAManagedCore.OpcUa;
using System.Text;
using FTOptix.Core;
using System.IO;
#endregion

#region Internal classes

public interface ProjectAnalyzer
{
    void Verify();
    string GetAnalysisReport();
    bool HasSomethingToOptimize();
    void Optimize();
    string AnalysisName();
}

public class DataItemTemplateAnalyzer : ProjectAnalyzer
{
    public DataItemTemplateAnalyzer(IContext context_)
    {
        context = context_;
    }

    /// <summary>
    /// The Verify method initializes a list of IUINode objects and then calls the respective verification functions for Report Data Item Templates and UIData Item Templates.
    /// </summary>
    /// <remarks>
    /// Initializes a list of IUINode objects.
    /// Calls the VerifyReportDataItemTemplates function.
    /// Calls the VerifyUIDataItemTemplates function.
    /// </remarks>
    public void Verify()
    {
        dataItemTemplatesToBeOptimized = new List<IUANode>();

        VerifyReportDataItemTemplates();
        VerifyUIDataItemTemplates();
    }

    /// <summary>
    /// Determines whether there are items to optimize based on the count of data item templates that need optimization.
    /// <example>
    /// For example:
    /// <code>
    /// bool hasOptimization = HasSomethingToOptimize();
    /// </code>
    /// will return true if there are data item templates to be optimized.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are items to optimize (true if there are data item templates to be optimized).
    /// </returns>
    public bool HasSomethingToOptimize()
    {
        return dataItemTemplatesToBeOptimized.Count != 0;
    }

    /// <summary>
    /// This method returns the analysis name for data item templates.
    /// <example>
    /// For example:
    /// <code>
    /// string analysisName = AnalysisName();
    /// </code>
    /// results in <c>analysisName</c> containing the text "Data item templates".
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the analysis name for data item templates.
    /// </returns>
    public string AnalysisName()
    {
        return "Data item templates";
    }

    /// <summary>
    /// Verifies report data item templates for the specified column type.
    /// <example>
    /// For example:
    /// <code>
    /// VerifyReportDataItemTemplates();
    /// </code>
    /// results in verifying all data item templates associated with the report data grid columns.
    /// </example>
    /// </summary>
    /// <remarks>
    /// This method checks that all necessary data item templates are available for the report's data grid columns.
    /// </remarks>
    private void VerifyReportDataItemTemplates()
    {
        var dataGridColumnType = context.GetObjectType(FTOptix.Report.ObjectTypes.ReportDataGridColumn);
        VerifyDataItemTemplates(dataGridColumnType.GetInstances(), uiNamespaceIndex);
    }

    /// <summary>
    /// Verifies the templates for DataGrid columns.
    /// </summary>
    private void VerifyUIDataItemTemplates()
    {
        var dataGridColumnType = context.GetObjectType(FTOptix.UI.ObjectTypes.DataGridColumn);
        VerifyDataItemTemplates(dataGridColumnType.GetInstances(), uiNamespaceIndex);
    }

    /// <summary>
    /// Verifies that each DataItemTemplate has a qualified browse name with the correct namespace index.
    /// If a template's namespace index does not match the specified index, it adds the template to the list of items to optimize.
    /// </summary>
    /// <param name="dataGridColumns">The collection of columns containing DataItemTemplates.</param>
    /// <param name="namespaceIndexToMatch">The expected namespace index for the templates.</param>
    private void VerifyDataItemTemplates(IReadOnlyList<IUANode> dataGridColumns, int namespaceIndexToMatch)
    {
        foreach (var dataGridColumn in dataGridColumns)
        {
            var dataGridItemTemplate = dataGridColumn.Children["DataItemTemplate"];
            if (dataGridItemTemplate == null)
                continue;

            if (dataGridItemTemplate.QualifiedBrowseName.NamespaceIndex != namespaceIndexToMatch)
                dataItemTemplatesToBeOptimized.Add(dataGridItemTemplate);
        }
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        if (!HasSomethingToOptimize())
            return "No DataItemTemplates to be optimized";

        StringBuilder stringBuilder = new StringBuilder();

        stringBuilder.AppendLine($"Number of DataItemTemplates to be optimized: {dataItemTemplatesToBeOptimized.Count}");
        stringBuilder.AppendLine("DataItemTemplates to be optimized:");
        foreach (var dataItemTemplate in dataItemTemplatesToBeOptimized)
            stringBuilder.AppendLine($"\t- {Log.Node(dataItemTemplate)}");

        return stringBuilder.ToString();
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {
        foreach (var dataItemTemplate in dataItemTemplatesToBeOptimized)
            dataItemTemplate.QualifiedBrowseName = new QualifiedName(uiNamespaceIndex, "DataItemTemplate");
    }

    private readonly int uiNamespaceIndex = FTOptix.UI.ObjectTypes.DataGridColumn.NamespaceIndex;
    private List<IUANode> dataItemTemplatesToBeOptimized;
    private readonly IContext context;
}

public class PrototypeComputer
{
    /// <summary>
    /// This method computes prototypes for the current project.
    /// <example>
    /// For example:
    /// <code>
    /// Dictionary<IUANode, IUANode> prototypes = ComputePrototypes();
    /// </code>
    /// results in <c>prototypes</c> containing prototype mappings based on the current project.
    /// </example>
    /// </summary>
    /// <returns>
    /// A dictionary mapping nodes to their respective prototypes.
    /// </returns>
    public Dictionary<IUANode, IUANode> ComputePrototypes()
    {
        return ComputePrototypes(Project.Current);
    }

    /// <summary>
    /// This method computes the prototypes for all nodes recursively within the given root node.
    /// <example>
    /// For example:
    /// <code>
    /// Dictionary<IUANode, IUANode> prototypes = ComputePrototypes(new IUANode());
    /// </code>
    /// results in <c>prototypes</c> containing the computed prototypes for each node.
    /// </example>
    /// </summary>
    /// <param name="rootNode">The root node to start the computation from.</param>
    /// <returns>A dictionary containing the computed prototypes for each node.</returns>
    /// <remarks>
    /// The computation starts with the given root node and proceeds recursively down the tree structure,
    /// computing the prototype for each node based on its children's prototypes.
    /// </remarks>
    /// </remarks>
    public Dictionary<IUANode, IUANode> ComputePrototypes(IUANode rootNode)
    {
        computedPrototypes = new Dictionary<IUANode, IUANode>();

        ComputePrototypeRecursive(rootNode);

        return computedPrototypes;
    }

    /// <summary>
    /// Recursively computes the prototype for each node in the tree.
    /// If the node is an object or variable, it adds its prototype directly.
    /// Otherwise, it recursively calls itself on each child node.
    /// </summary>
    /// <param name="node">The root node of the tree to compute prototypes for.</param>
    /// <returns>A dictionary containing the computed prototypes for all nodes.</returns>
    /// <remarks>
    /// Assumes that 'ComputePrototype' is a predefined function that calculates the prototype of a given node.
    /// </remarks>
    private void ComputePrototypeRecursive(IUANode node)
    {
        if (node.IsObjectOrVariable())
            computedPrototypes.Add(node, ComputePrototype(node));

        foreach (var childNode in node.Children)
            ComputePrototypeRecursive(childNode);
    }

    /// <summary>
    /// This method computes the prototype for a given node by traversing its owner hierarchy until it finds a suitable match or reaches the root.
    /// <example>
    /// For example:
    /// <code>
    /// IUANode prototype = ComputePrototype(node);
    /// </code>
    /// will return the prototype node based on the provided criteria.
    /// </example>
    /// </summary>
    /// <param name="node">The node whose prototype needs to be computed.</param>
    /// <returns>The computed prototype node.</returns>
    /// <remarks>
    /// The method uses a breadth-first search approach to traverse the owner hierarchy of the input node.
    /// It checks each node's type properties and super types to find the closest matching node.
    /// If a matching node is found, it updates the current prototype accordingly.
    /// </remarks>
    private IUANode ComputePrototype(IUANode node)
    {
        List<QualifiedName> browsePath = new List<QualifiedName>();
        IUANode matchingNode = null, newMatchingNode = null;

        while (node != null)
        {
            browsePath.Add(node.QualifiedBrowseName);

            node = node.Owner;
            if (node == null)
                return matchingNode;

            if (node.IsObjectTypeOrVariableType())
                newMatchingNode = FindNodeInTypeOrSuperType(node.GetSuperType(), browsePath);
            else if (node.IsObjectOrVariable())
                newMatchingNode = FindNodeInTypeOrSuperType(node.GetTypeNode(), browsePath);
            else
                matchingNode = null;

            if (newMatchingNode != null)
                matchingNode = newMatchingNode;
        }

        return matchingNode;
    }

    /// <summary>
    /// This method finds a node within a specified path starting from a given node or its super types.
    /// If found, it returns the node; otherwise, it returns null.
    /// </summary>
    /// <param name="typeNode">The current node to start searching from.</param>
    /// <param name="browsePath">A list containing paths through which to search for the desired node.</param>
    /// <returns>The found node or null if not found.</returns>
    /// <remarks>
    /// The method traverses up the inheritance hierarchy until it either finds a matching node or reaches the root.
    /// </remarks>
    private IUANode FindNodeInTypeOrSuperType(IUANode typeNode, List<QualifiedName> browsePath)
    {
        while (typeNode != null)
        {
            var childNode = FindNode(typeNode, browsePath);
            if (childNode != null)
                return childNode;

            typeNode = typeNode.GetSuperType();
        }

        return null;
    }

    /// <summary>
    /// This method traverses the node hierarchy starting from the given parent node using the provided browse path list.
    /// It returns the last matched node or null if no match is found.
    /// </summary>
    /// <param name="parentNode">The parent node to start traversal from.</param>
    /// <param name="browsePath">A list containing QualifiedName references representing the path to traverse.</param>
    /// <returns>The last matched node in the hierarchy or null if no match is found.</returns>
    /// <remarks>
    /// The method iterates backward through the browse path, checking each reference against the current node's owner.
    /// If a matching node is found, it updates the currentNode accordingly until reaching the end of the browse path.
    /// </remarks>
    private IUANode FindNode(IUANode parentNode, List<QualifiedName> browsePath)
    {
        IUANode currentNode = parentNode;

        for (int i = browsePath.Count - 1; i >= 0; --i)
        {
            var childNode = currentNode.Refs.GetNode(browsePath[i]);
            if (childNode == null)
                return null;

            if (childNode.Owner != currentNode)
                return null;

            currentNode = childNode;
        }

        return currentNode;
    }

    private Dictionary<IUANode, IUANode> computedPrototypes;
}

public class OptionalInstanceDeclarationOptimizer
{
    /// <summary>
    /// This method iterates through the provided dictionary of prototype nodes and verifies that each node has the correct prototype.
    /// If the prototype changes for an existing node, it calls VerifyOptionalInstanceDeclarations with the original prototype.
    /// </summary>
    /// <param name="prototypesToApply">Dictionary containing nodes and their corresponding prototypes to apply.</param>
    /// <returns>A report indicating whether all variables have been materialized successfully.</returns>
    /// <remarks>
    /// VerifyOptionalInstanceDeclarations checks optional instance declarations based on the old prototype before the change.
    /// </remarks>
    public void Verify(Dictionary<IUANode, IUANode> prototypesToApply_)
    {
        prototypesToApply = prototypesToApply_;

        variablesToBeMaterializedByNode = new Dictionary<IUANode, List<VariableToBeMaterialized>>();

        foreach (var item in prototypesToApply)
        {
            var node = item.Key;
            var newPrototype = item.Value;
            var previousPrototype = node.GetPrototype();

            if (previousPrototype != null && previousPrototype != newPrototype)
                VerifyOptionalInstanceDeclarations(node, previousPrototype);
        }

        report = IterateVariablesToBeMaterialized(false);
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        return report;
    }

    /// <summary>
    /// This method checks if there are any variables to be materialized by the node.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = SomethingToOptimize();
    /// </code>
    /// results in <c>result</c> being true if there are variables to be materialized, otherwise false.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are variables to be materialized by the node.
    /// </returns>
    /// <remarks>
    /// The method compares the count of variables to be materialized with zero.
    /// If the count is non-zero, it returns true; otherwise, it returns false.
    /// </remarks>
    public bool SomethingToOptimize()
    {
        return variablesToBeMaterializedByNode.Count != 0;
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {
        report = IterateVariablesToBeMaterialized(true);
    }

    /// <summary>
    /// This method verifies optional instance declarations for a given node.
    /// If the node has no references to the specified browse name, it checks the previous prototype for a variable with the same name.
    /// If found, it checks for a converter or dynamic link.
    /// If neither is present, it creates a new variable with the specified browse name and sets its value.
    /// If a converter or dynamic link is found, it logs an error message.
    /// </summary>
    private void VerifyOptionalInstanceDeclarations(IUANode node, IUANode previousPrototype)
    {
        var variablesToBeMaterialized = new List<VariableToBeMaterialized>();
        var instanceDeclarationBrowseNames = GetOptionalInstanceDeclarationBrowseNames(node);
        foreach (var browseName in instanceDeclarationBrowseNames)
        {
            if (node.Refs.GetVariable(browseName) != null)
                continue;

            var variableOnPreviousPrototype = GetVariableOnPreviousPrototype(previousPrototype, browseName);
            if (variableOnPreviousPrototype == null)
            {
                Log.Error($"Unable to retrieve variable {browseName} on node {Log.Node(previousPrototype)}");
                continue;
            }

            var converter = variableOnPreviousPrototype.Refs.GetNode(FTOptix.CoreBase.ReferenceTypes.HasConverter);
            if (converter != null)
            {
                Log.Error($"Unexpected converter {converter.BrowseName} on {Log.Node(variableOnPreviousPrototype)}, " +
                    $"previous prototype for variable '{browseName}' on node {Log.Node(node)}. New prototype for node will be " +
                    $"{(prototypesToApply[node] != null ? Log.Node(prototypesToApply[node]) : "null")}.");
                continue;
            }

            var dynamicLink = variableOnPreviousPrototype.Refs.GetNode(FTOptix.CoreBase.ReferenceTypes.HasDynamicLink) as DynamicLink;
            if (dynamicLink != null)
            {
                string dynamicLinkPath = dynamicLink.Value;
                if (!dynamicLink.Children.Any() && dynamicLinkPath.StartsWith("{NodeId:"))
                {
                    var pointedVariable = node.Context.ResolvePath(dynamicLinkPath).ResolvedNode as IUAVariable;
                    if (pointedVariable != null)
                    {
                        var dynamicLinkToMaterialize = new VariableToBeMaterialized();
                        dynamicLinkToMaterialize.isDynamicLink = true;
                        dynamicLinkToMaterialize.BrowseName = browseName;
                        dynamicLinkToMaterialize.PointedVariable = pointedVariable;
                        dynamicLinkToMaterialize.DynamicLinkMode = dynamicLink.Mode;
                        variablesToBeMaterialized.Add(dynamicLinkToMaterialize);

                        continue;
                    }
                }

                Log.Error($"Unexpected dynamic link {dynamicLink.BrowseName} on {Log.Node(variableOnPreviousPrototype)}, " +
                    $"previous prototype for variable '{browseName}' on node {Log.Node(node)}. New prototype for node will be " +
                    $"{(prototypesToApply[node] != null ? Log.Node(prototypesToApply[node]) : "null")}.");
                continue;
            }

            var objectValue = GetNewOptionalVariableValue(node, browseName);
            var previousPrototypeValue = variableOnPreviousPrototype.Value;
            if ((objectValue.Value == null && previousPrototypeValue.Value == null) || (objectValue.Value != null && objectValue == previousPrototypeValue))
                continue;

            var variableToMaterialize = new VariableToBeMaterialized();
            variableToMaterialize.BrowseName = browseName;
            variableToMaterialize.ObjectValue = objectValue;
            variableToMaterialize.PreviousPrototypeValue = previousPrototypeValue;
            variablesToBeMaterialized.Add(variableToMaterialize);
        }

        if (variablesToBeMaterialized.Count > 0)
            variablesToBeMaterializedByNode.Add(node, variablesToBeMaterialized);
    }

    /// <summary>
    /// This method iterates through the list of variables to be materialized and generates a report.
    /// If the fix parameter is true, it applies the fixes to the variables.
    /// </summary>
    /// <param name="fix">A boolean indicating whether to apply the fixes or not.</param>
    /// <returns>A string containing the report of changes made.</returns>
    private string IterateVariablesToBeMaterialized(bool fix)
    {
        if (variablesToBeMaterializedByNode.Count == 0)
            return "No optional variables to be materialized";

        StringBuilder stringBuilder = new StringBuilder();

        foreach (var item in variablesToBeMaterializedByNode)
        {
            var node = item.Key;
            var variablesToBeMaterialized = item.Value;
            stringBuilder.AppendLine($"Changes after prototype fix for {Log.Node(node)}:");
            foreach (var variableToBeMaterialized in variablesToBeMaterialized)
            {
                if (variableToBeMaterialized.isDynamicLink)
                {
                    stringBuilder.AppendLine($"\t- {variableToBeMaterialized.BrowseName} dynamic link to {Log.Node(variableToBeMaterialized.PointedVariable)}");

                    if (fix)
                    {
                        var logAfterFix = FixDynamicLink(node, variableToBeMaterialized);
                        stringBuilder.Append($"\t\t {logAfterFix}");
                    }
                }
                else
                {
                    stringBuilder.AppendLine($"\t- {variableToBeMaterialized.BrowseName} value: {variableToBeMaterialized.ObjectValue} -> {variableToBeMaterialized.PreviousPrototypeValue}");

                    if (fix)
                    {
                        var logAfterFix = FixOptionalVariable(node, variableToBeMaterialized);
                        stringBuilder.Append($"\t\t {logAfterFix}");
                    }
                }
            }
        }

        return stringBuilder.ToString();
    }

    /// <summary>
    /// This method fixes a dynamically linked variable by creating a new reference with the specified dynamic link mode.
    /// It updates the prototypes for both the newly materialized variable and its dynamic link.
    /// The resulting prototype is logged.
    /// </summary>
    /// <param name="node">The node that contains the dynamically linked variable.</param>
    /// <param name="dynamicLinkToBeMaterialized">Information about the dynamic link to be materialized.</param>
    /// <returns>A log message indicating the updated prototype.</returns>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// var newVariable = GetOrCreateVariable(node, dynamicLinkToBeMaterialized.BrowseName);
    /// newVariable.SetDynamicLink(dynamicLinkToBeMaterialized.PointedVariable, dynamicLinkToBeMaterialized.DynamicLinkMode);
    /// var newDynamicLink = newVariable.Refs.GetVariable(FTOptix.CoreBase.ReferenceTypes.HasDynamicLink);
    /// ComputePrototypeForNewlyMaterializedVariable(newVariable);
    /// ComputePrototypeForNewlyMaterializedVariable(newDynamicLink);
    /// Console.WriteLine($"new prototype: {Log.Node(newVariable.Prototype)}");
    /// </code>
    /// Results in logging a message containing the updated prototype.
    /// </remarks>
    private string FixDynamicLink(IUANode node, VariableToBeMaterialized dynamicLinkToBeMaterialized)
    {
        var newVariable = GetOrCreateVariable(node, dynamicLinkToBeMaterialized.BrowseName);
        newVariable.SetDynamicLink(dynamicLinkToBeMaterialized.PointedVariable, dynamicLinkToBeMaterialized.DynamicLinkMode);
        var newDynamicLink = newVariable.Refs.GetVariable(FTOptix.CoreBase.ReferenceTypes.HasDynamicLink);

        ComputePrototypeForNewlyMaterializedVariable(newVariable);
        ComputePrototypeForNewlyMaterializedVariable(newDynamicLink);

        return $"new prototype: {Log.Node(newVariable.Prototype)}";
    }

    /// <summary>
    /// This method fixes an optional variable by setting its value based on the previous prototype value and then computes the new prototype for the newly materialized variable.
    /// </summary>
    /// <param name="node">The original node from which the variable was derived.</param>
    /// <param name="variableToBeMaterialized">The variable that needs to be fixed and materialized.</param>
    /// <returns>A string representing the new prototype after the fix.</returns>
    private string FixOptionalVariable(IUANode node, VariableToBeMaterialized variableToBeMaterialized)
    {
        var materialized = GetOrCreateVariable(node, variableToBeMaterialized.BrowseName);
        materialized.Value = variableToBeMaterialized.PreviousPrototypeValue;

        ComputePrototypeForNewlyMaterializedVariable(materialized);

        return $"new prototype {Log.Node(materialized.Prototype)}";
    }

    /// <summary>
    /// This method retrieves optional instance declarations for a given node.
    /// If no object or variable is found, an empty list is returned.
    /// It iterates through each type node, filters out variable declarations,
    /// identifies optional ones, and adds their browse names to the result list.
    /// The process continues recursively with super types until all nodes are processed.
    /// </summary>
    /// <param name="node">The node from which to retrieve instance declarations.</param>
    /// <returns>A list containing unique optional instance declaration browse names.</returns>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// List<string> result = GetOptionalInstanceDeclarationBrowseNames(node);
    /// </code>
    /// Results in <c>result</c> containing unique optional instance declaration browse names.
    /// </remarks>
    private List<string> GetOptionalInstanceDeclarationBrowseNames(IUANode node)
    {
        IUANode typeNode = null;
        if (node.IsObjectOrVariable())
            typeNode = node.GetTypeNode();
        else if (node.IsObjectTypeOrVariableType())
            typeNode = node;

        if (typeNode == null)
            return new List<string>();

        List<string> result = new List<string>();
        while (typeNode != null)
        {
            var variableInstanceDeclarations = typeNode.Children.OfType<IUAVariable>();
            var optionalInstanceDeclarations = variableInstanceDeclarations.Where(v => v.ModellingRule == NamingRuleType.Optional);
            foreach (var instanceDeclaration in optionalInstanceDeclarations)
            {
                if (!result.Contains(instanceDeclaration.BrowseName))
                    result.Add(instanceDeclaration.BrowseName);
            }

            typeNode = typeNode.GetSuperType();
        }

        return result;
    }

    /// <summary>
    /// This method retrieves a variable from the previous prototype of a given node.
    /// If the variable is not found, it continues searching through the super types.
    /// If a variable is found with the same name and a non-null modelling rule, it returns that variable.
    /// If no variable is found, it returns null.
    /// </summary>
    /// <param name="node">The node from which to retrieve the variable.</param>
    /// <param name="name">The name of the variable to be retrieved.</param>
    /// <returns>The found variable or null if not found.</returns>
    private IUAVariable GetVariableOnPreviousPrototype(IUANode node, string name)
    {
        var instanceVariable = node.Refs.GetVariable(name);
        if (instanceVariable != null)
            return instanceVariable;

        var prototype = node;
        while (prototype != null)
        {
            instanceVariable = prototype.Refs.GetVariable(name);
            if (instanceVariable != null && instanceVariable.ModellingRule != NamingRuleType.None)
                return instanceVariable;

            prototype = prototype.GetPrototype();
        }

        var superType = node.GetTypeNode();
        while (superType != null)
        {
            instanceVariable = superType.Refs.GetVariable(name);
            if (instanceVariable != null && instanceVariable.ModellingRule != NamingRuleType.None)
                return instanceVariable;

            superType = superType.GetSuperType();
        }

        return null;
    }

    /// <summary>
    /// This method attempts to retrieve an optional variable value from the given node's references or its superclass types.
    /// If found, it returns the value; otherwise, it creates a new empty UAValue object.
    /// </summary>
    /// <param name="node">The node from which to retrieve the variable value.</param>
    /// <param name="name">The name of the variable to be retrieved.</param>
    /// <returns>An empty UAValue object if no matching variable is found, otherwise the value of the variable.</returns>
    /// <remarks>
    /// The search starts with the node itself and then proceeds up through its superclasses until a match is found or all possibilities are exhausted.
    /// If multiple variables exist with the same name but different ModellingRules, only one will be returned.
    /// </remarks>
    private UAValue GetNewOptionalVariableValue(IUANode node, string name)
    {
        IUAVariable instanceVariable;
        var prototype = prototypesToApply[node];
        while (prototype != null)
        {
            instanceVariable = prototype.Refs.GetVariable(name);
            if (instanceVariable != null && instanceVariable.ModellingRule != NamingRuleType.None)
                return instanceVariable.Value;

            var oldPrototype = prototype;
            if (!prototypesToApply.TryGetValue(oldPrototype, out prototype))
                break;
        }

        var superType = node.GetTypeNode();
        while (superType != null)
        {
            instanceVariable = superType.Refs.GetVariable(name);
            if (instanceVariable != null && instanceVariable.ModellingRule != NamingRuleType.None)
                return instanceVariable.Value;

            superType = superType.GetSuperType();
        }

        return new UAValue();
    }

    /// <summary>
    /// This method attempts to get or create a variable on an IUANode based on its type.
    /// If the node is an object, it calls the object's GetOrCreateVariable method.
    /// If it's a variable, it directly returns the variable instance.
    /// It handles different types like objects, variables, object types, and variable types by delegating to their respective GetOrCreateVariable methods.
    /// The returned value can be null if no matching variable was found.
    /// </summary>
    /// <param name="node">The IUANode to search for the variable on.</param>
    /// <param name="name">The name of the variable to find or create.</param>
    /// <returns>An IUAVariable instance representing the variable, or null if not found.</returns>
    private IUAVariable GetOrCreateVariable(IUANode node, string name)
    {
        if (node is IUAObject obj)
            return obj.GetOrCreateVariable(name);

        if (node is IUAVariable variable)
            return variable.GetOrCreateVariable(name);

        if (node is IUAObjectType objectType)
            return objectType.GetOrCreateVariable(name);

        if (node is IUAVariableType variableType)
            return variableType.GetOrCreateVariable(name);

        return null;
    }

    /// <summary>
    /// This method computes prototypes for a newly materialized variable.
    /// <example>
    /// For example:
    /// <code>
    /// IUAVariable variable = ...; // Assume this variable has been created or retrieved.
    /// ComputePrototypeForNewlyMaterializedVariable(variable);
    /// </code>
    /// After execution, <c>variable.Prototype</c> will be set to the appropriate prototype based on its key.
    /// </example>
    /// </summary>
    /// <param name="variable">The variable whose prototype needs to be computed.</param>
    /// <remarks>
    /// The method creates an instance of <see cref="PrototypeComputer" />, calls its <see cref="ComputePrototypes"/> method with the provided variable, 
    /// finds the first matching prototype using <see cref="FirstOrDefault"/>, and sets it to the variable's prototype property.
    /// </remarks>
    private void ComputePrototypeForNewlyMaterializedVariable(IUAVariable variable)
    {
        var prototypeComputer = new PrototypeComputer();
        var computedPrototypes = prototypeComputer.ComputePrototypes(variable);
        var correctPrototype = computedPrototypes.FirstOrDefault(k => k.Key == variable).Value;
        variable.Prototype = correctPrototype as IUAVariable;
    }

    class VariableToBeMaterialized
    {
        public string BrowseName;
        public UAValue ObjectValue;
        public UAValue PreviousPrototypeValue;
        public bool isDynamicLink = false;
        public IUAVariable PointedVariable;
        public DynamicLinkMode DynamicLinkMode;
    }

    private Dictionary<IUANode, List<VariableToBeMaterialized>> variablesToBeMaterializedByNode;
    private Dictionary<IUANode, IUANode> prototypesToApply;
    private string report;
}

public class OptionalInstanceDeclarationAnalyzer : ProjectAnalyzer
{
    public OptionalInstanceDeclarationAnalyzer()
    {
        optionalInstanceDeclarationOptimizer = new OptionalInstanceDeclarationOptimizer();
    }

    /// <summary>
    /// This method returns the analysis name for data item templates.
    /// <example>
    /// For example:
    /// <code>
    /// string analysisName = AnalysisName();
    /// </code>
    /// results in <c>analysisName</c> containing the text "Data item templates".
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the analysis name for data item templates.
    /// </returns>
    public string AnalysisName()
    {
        return "Optional instance declarations";
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        return optionalInstanceDeclarationOptimizer.GetAnalysisReport();
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {
        optionalInstanceDeclarationOptimizer.Optimize();
    }

    /// <summary>
    /// Determines whether there are items to optimize based on the count of data item templates that need optimization.
    /// <example>
    /// For example:
    /// <code>
    /// bool hasOptimization = HasSomethingToOptimize();
    /// </code>
    /// will return true if there are data item templates to be optimized.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are items to optimize (true if there are data item templates to be optimized).
    /// </returns>
    public bool HasSomethingToOptimize()
    {
        return optionalInstanceDeclarationOptimizer.SomethingToOptimize();
    }

    /// <summary>
    /// The Verify method initializes a list of IUINode objects and then calls the respective verification functions for Report Data Item Templates and UIData Item Templates.
    /// </summary>
    /// <remarks>
    /// Initializes a list of IUINode objects.
    /// Calls the VerifyReportDataItemTemplates function.
    /// Calls the VerifyUIDataItemTemplates function.
    /// </remarks>
    public void Verify()
    {
        var computer = new PrototypeComputer();
        var computedPrototypes = computer.ComputePrototypes();
        optionalInstanceDeclarationOptimizer.Verify(computedPrototypes);
    }

    private readonly OptionalInstanceDeclarationOptimizer optionalInstanceDeclarationOptimizer;
}

public class InstanceDeclarationAnalyzer : ProjectAnalyzer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InstanceDeclarationAnalyzer"/> class with the specified context.
    /// </summary>
    /// <param name="context">The context for analysis.</param>
    /// <remarks></remarks>
    public InstanceDeclarationAnalyzer(IContext context_)
    {
        context = context_;
    }

    /// <summary>
    /// The Verify method initializes a list of IUINode objects and then calls the respective verification functions for Report Data Item Templates and UIData Item Templates.
    /// </summary>
    /// <remarks>
    /// Initializes a list of IUINode objects.
    /// Calls the VerifyReportDataItemTemplates function.
    /// Calls the VerifyUIDataItemTemplates function.
    /// </remarks>
    public void Verify()
    {
        duplicatedNodes = new List<Tuple<string, List<IUANode>>>();

        var baseObjectType = context.GetObjectType(OpcUa.ObjectTypes.BaseObjectType);
        VisitType(baseObjectType);

        var baseVariableType = context.GetVariableType(OpcUa.VariableTypes.BaseVariableType);
        VisitType(baseVariableType);

        report = SerializeVerificationResult();
    }

    /// <summary>
    /// Determines whether there are items to optimize based on the count of data item templates that need optimization.
    /// <example>
    /// For example:
    /// <code>
    /// bool hasOptimization = HasSomethingToOptimize();
    /// </code>
    /// will return true if there are data item templates to be optimized.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are items to optimize (true if there are data item templates to be optimized).
    /// </returns>
    public bool HasSomethingToOptimize()
    {
        return duplicatedNodes.Count != 0;
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        return report;
    }

    /// <summary>
    /// This method returns the analysis name for data item templates.
    /// <example>
    /// For example:
    /// <code>
    /// string analysisName = AnalysisName();
    /// </code>
    /// results in <c>analysisName</c> containing the text "Data item templates".
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the analysis name for data item templates.
    /// </returns>
    public string AnalysisName()
    {
        return "Duplicated properties";
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {
        StringBuilder stringBuilder = new StringBuilder();
        foreach (var duplicatedNode in duplicatedNodes)
        {
            foreach (var node in duplicatedNode.Item2.Skip(1))
            {
                var owner = node.Owner;
                stringBuilder.AppendLine($"Removed duplicated node {Log.Node(node)} - NodeId: {node.NodeId}");
                owner.Remove(node);
            }
        }

        report = stringBuilder.ToString();
    }

    /// <summary>
    /// Serializes the verification result into a formatted string.
    /// <example>
    /// For example:
    /// <code>
    /// string serializedResult = SerializeVerificationResult();
    /// </code>
    /// results in <c>serializedResult</c> containing the specified information about duplicated nodes.
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representation of the serialized verification result.
    /// </returns>
    /// <remarks>
    /// The method iterates over a list of duplicated nodes, each containing a set of node IDs that were found to be duplicated.
    /// Each duplicate is represented by its unique identifier followed by a list of all occurrences of that duplicate.
    /// </remarks>
    private string SerializeVerificationResult()
    {
        StringBuilder stringBuilder = new StringBuilder();

        stringBuilder.AppendLine($"{Environment.NewLine}Number of duplicated instance declarations {duplicatedNodes.Count}");

        foreach (var duplicatedNode in duplicatedNodes)
        {
            stringBuilder.AppendLine($"Duplicated node {duplicatedNode.Item1}");
            foreach (var node in duplicatedNode.Item2)
                stringBuilder.AppendLine($"\t{node.NodeId}");
        }

        return stringBuilder.ToString();
    }

    /// <summary>
    /// Recursively visits each subtype of the given node and its instances.
    /// </summary>
    /// <param name="type">The node to visit.</param>
    /// <remarks>
    /// Subtypes are visited first, followed by their instances.
    /// Instances are verified before visiting subtypes.
    /// </remarks>
    private void VisitType(IUANode type)
    {
        var subtypes = type.Refs.GetNodes(OpcUa.ReferenceTypes.HasSubtype, false);
        var instanceDeclarations = type.Children.Except(subtypes);

        VerifyInstanceDeclarations(instanceDeclarations);

        foreach (var subtype in subtypes)
            VisitType(subtype);
    }

    /// <summary>
    /// This method iterates through each node declaration and verifies its instances within their children nodes.
    /// It finds duplicated nodes across all declarations and calls itself recursively for each child's instances.
    /// </summary>
    /// <param name="instanceDeclarations">An enumerable collection of IUANode representing different node declarations.</param>
    /// <remarks>
    /// If an instance declaration contains duplicate nodes, it throws a System.ArgumentNullException indicating that multiple nodes with the same identifier were found.
    /// </remarks>
    private void VerifyInstanceDeclarations(IEnumerable<IUANode> instanceDeclarations)
    {
        FindDuplicatedNodes(instanceDeclarations);

        foreach (var instanceDeclaration in instanceDeclarations)
            VerifyInstanceDeclarations(instanceDeclaration.Children);
    }

    /// <summary>
    /// This method finds duplicate nodes within the given IEnumerable of IUANode objects by grouping them based on their qualified browse names.
    /// If duplicates are found, it adds each group as a tuple containing the first node in the group and the entire group itself to the duplicatedNodes collection.
    /// </summary>
    /// <param name="childNodes">The list of nodes to search for duplicates.</param>
    /// <returns>A collection of tuples where each tuple contains a duplicate node and its grouped siblings.</returns>
    private void FindDuplicatedNodes(IEnumerable<IUANode> childNodes)
    {
        var nodeGroups = GroupNodesByQualifiedBrowseName(childNodes);
        foreach (var nodeGroup in nodeGroups)
        {
            if (nodeGroup.Count > 1)
                duplicatedNodes.Add(Tuple.Create(Log.Node(nodeGroup.First()), nodeGroup));
        }
    }

    /// <summary>
    /// Groups nodes by their qualified browse names and selects lists from each group.
    /// <example>
    /// For example:
    /// <code>
    /// var groupedNodes = GroupNodesByQualifiedBrowseName(nodes);
    /// </code>
    /// Results in <c>groupedNodes</c> containing lists of nodes with matching qualified browse names.
    /// </example>
    /// </summary>
    /// <param name="childNodes">A collection of UI nodes to be grouped.</param>
    /// <returns>A sequence of lists, where each list contains nodes that have the same qualified browse name.</returns>
    /// <remarks>
    /// The method groups all nodes by their qualified browse name using LINQ's GroupBy method,
    /// then selects a list from each resulting group.
    /// </remarks>
    private IEnumerable<List<IUANode>> GroupNodesByQualifiedBrowseName(IEnumerable<IUANode> childNodes)
    {
        return childNodes.GroupBy(x => x.QualifiedBrowseName).Select(g => g.ToList());
    }

    private List<Tuple<string, List<IUANode>>> duplicatedNodes;
    private readonly IContext context;
    private string report;
}

public static class PrototypeAnalyzerExtensions
{
    /// <summary>
    /// This extension method checks the type of the given <see cref="IUANode"/> object and returns its corresponding <see cref="IUAObjectType"/>.
    /// If the node is an instance of <see cref="IUAObject"/>, it returns the <see cref="IUAObject"/>'s <see cref="IUAObject.Type"/>.
    /// If the node is an instance of <see cref="IUAVariable"/>, it returns the <see cref="IUAVariable"/>'s <see cref="IUAVariable.Type"/>.
    /// Otherwise, it returns null.
    /// </summary>
    /// <param name="node">The node to check for its type.</param>
    /// <returns>The <see cref="IUAObjectType"/> of the node or null if it's neither an <see cref="IUAObject"/> nor an <see cref="IUAVariable"/>.</returns>
    public static IUANode GetTypeNode(this IUANode node)
    {
        if (node is IUAObject obj)
            return obj.ObjectType;

        if (node is IUAVariable var)
            return var.VariableType;

        return null;
    }

    /// <summary>
    /// This extension method checks if the given node is an instance of IUAObjectType or IUAVariableType.
    /// If it's either type, it returns their respective SuperType.
    /// Otherwise, it returns null.
    /// </summary>
    /// <param name="node">The node to check.</param>
    /// <returns>The super type of the node, or null if not applicable.</returns>
    public static IUANode GetSuperType(this IUANode node)
    {
        if (node is IUAObjectType objType)
            return objType.SuperType;

        if (node is IUAVariableType varType)
            return varType.SuperType;

        return null;
    }

    /// <summary>
    /// Determines if the given node is an instance of ObjectType or VariableType.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = node.IsObjectTypeOrVariableType();
    /// </code>
    /// results in <c>result</c>'s having the value true if the node is either ObjectType or VariableType.
    /// </example>
    /// </summary>
    /// <param name="node">The node to check.</param>
    /// <returns>
    /// A boolean indicating whether the node is an instance of ObjectType or VariableType.
    /// </returns>
    public static bool IsObjectTypeOrVariableType(this IUANode node)
    {
        return node.NodeClass == NodeClass.ObjectType || node.NodeClass == NodeClass.VariableType;
    }

    /// <summary>
    /// Checks if the given node is an object or variable.
    /// </summary>
    /// <param name="node">The node to check.</param>
    /// <returns>
    /// True if the node is an object or variable, false otherwise.
    /// </returns>
    /// <remarks>
    /// Returns true if the node's class is either Object or Variable.
    /// </remarks>
    public static bool IsObjectOrVariable(this IUANode node)
    {
        return node.NodeClass == NodeClass.Object || node.NodeClass == NodeClass.Variable;
    }

    /// <summary>
    /// This extension method checks if the given node is an instance of IUAObject or IUAVariable and returns their prototype.
    /// If neither is found, it returns null.
    /// </summary>
    /// <param name="node">The node to check and retrieve its prototype from.</param>
    /// <returns>The prototype of the node as an IUANode object, or null if no suitable prototype could be found.</returns>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// IUANode prototype = node.GetPrototype();
    /// </code>
    /// would return the prototype of the node or null.
    /// </remarks>
    public static IUANode GetPrototype(this IUANode node)
    {
        if (node is IUAObject obj)
            return obj.Prototype;

        if (node is IUAVariable var)
            return var.Prototype;

        return null;
    }

    /// <summary>
    /// Sets the prototype for an object or variable.
    /// If the node is an instance of IUAObject, it sets its Prototype property to the provided prototype.
    /// If the node is an instance of IUAVariable, it sets its Prototype property to the provided prototype.
    /// </summary>
    /// <param name="node">The node whose prototype needs to be set.</param>
    /// <param name="prototype">The prototype to set for the node.</param>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// IUANode myNode = new IUANode();
    /// IUANode anotherNode = new IUANode();
    /// SetPrototype(myNode, anotherNode);
    /// </code>
    /// This will set the Prototype of myNode to anotherNode.
    /// </remarks>
    public static void SetPrototype(this IUANode node, IUANode prototype)
    {
        if (node is IUAObject obj)
            obj.Prototype = (IUAObject)prototype;
        else if (node is IUAVariable var)
            var.Prototype = (IUAVariable)prototype;
    }

    /// <summary>
    /// Retrieves a list of instances based on a specific type definition from an inverse reference.
    /// <example>
    /// For example:
    /// <code>
    /// var instances = instanceNode.GetInstances();
    /// </code>
    /// results in <c>instances</c> containing nodes with the specified type definition.
    /// </example>
    /// </summary>
    /// <returns>
    /// An immutable list of <see cref="IUANode"/> objects representing instances matching the criteria.
    /// </returns>
    public static IReadOnlyList<IUANode> GetInstances(this IUANode node)
    {
        return node.InverseRefs.GetNodes(UAManagedCore.OpcUa.ReferenceTypes.HasTypeDefinition, false);
    }
}

public class ModellingRuleAnalyzer : ProjectAnalyzer
{
    /// <summary>
    /// Initializes the ModellingRuleAnalyzer with the given context.
    /// Determines the TagImporter namespace index and object type if present.
    /// </summary>
    /// <param name="context">The context for the analysis.</param>
    /// <remarks>
    /// If the TagImporter namespace index is found, it retrieves its object type.
    /// </remarks>
    public ModellingRuleAnalyzer(IContext context_)
    {
        context = context_;

        int tagImporterNamespaceIndex = context.GetNamespaceIndex("urn:FTOptix:TagImporter");
        if (tagImporterNamespaceIndex != NodeId.InvalidNamespaceIndex)
            tagImporterObjectType = context.GetObjectType(new NodeId(tagImporterNamespaceIndex, 1));
    }

    /// <summary>
    /// The Verify method initializes a list of IUINode objects and then calls the respective verification functions for Report Data Item Templates and UIData Item Templates.
    /// </summary>
    /// <remarks>
    /// Initializes a list of IUINode objects.
    /// Calls the VerifyReportDataItemTemplates function.
    /// Calls the VerifyUIDataItemTemplates function.
    /// </remarks>
    public void Verify()
    {
        nodesWithoutModellingRule = new List<IUANode>();

        var baseObjectType = context.GetObjectType(OpcUa.ObjectTypes.BaseObjectType);
        VisitType(baseObjectType);

        var baseVariableType = context.GetVariableType(OpcUa.VariableTypes.BaseVariableType);
        VisitType(baseVariableType);

        SerializeVerificationResult();
    }

    /// <summary>
    /// Determines whether there are items to optimize based on the count of data item templates that need optimization.
    /// <example>
    /// For example:
    /// <code>
    /// bool hasOptimization = HasSomethingToOptimize();
    /// </code>
    /// will return true if there are data item templates to be optimized.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are items to optimize (true if there are data item templates to be optimized).
    /// </returns>
    public bool HasSomethingToOptimize()
    {
        return nodesWithoutModellingRule.Count != 0;
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        return stringBuilder.ToString();
    }

    /// <summary>
    /// This method returns the analysis name for data item templates.
    /// <example>
    /// For example:
    /// <code>
    /// string analysisName = AnalysisName();
    /// </code>
    /// results in <c>analysisName</c> containing the text "Data item templates".
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the analysis name for data item templates.
    /// </returns>
    public string AnalysisName()
    {
        return "Modelling Rules";
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {
        stringBuilder.Clear();
        foreach (var node in nodesWithoutModellingRule)
        {
            var modellingRule = FindModellingRule(node);
            node.ModellingRule = modellingRule;
            stringBuilder.AppendLine($"Set modelling rule {modellingRule} to node {Log.Node(node)}");
        }
    }

    /// <summary>
    /// This method finds the appropriate modelling rule for a given UANode based on its properties.
    /// If the node has an input or output argument, it checks if the owner's ModellingRule is Mandatory.
    /// Otherwise, it retrieves the prototype and sets its ModellingRule accordingly.
    /// The method logs the change to the logging system and returns the new ModellingRule.
    /// </summary>
    /// <param name="node">The node whose ModellingRule needs to be set.</param>
    /// <returns>The ModellingRule type that will be applied to the prototype.</returns>
    /// <remarks>
    /// If no ModellingRule is found in the prototype, one is determined by finding the most specific parent with a non-None ModellingRule.
    /// </remarks>
    public NamingRuleType FindModellingRule(IUANode node)
    {
        if (IsInputOrOutputArgument(node))
        {
            if (node.Owner.ModellingRule == NamingRuleType.Mandatory)
                return NamingRuleType.Mandatory;
        }

        var prototype = node.GetPrototype();
        if (prototype == null)
            return NamingRuleType.Mandatory;

        if (prototype.ModellingRule != NamingRuleType.None)
            return prototype.ModellingRule;

        var modellingRule = FindModellingRule(prototype);
        prototype.ModellingRule = modellingRule;
        stringBuilder.AppendLine($"Set modelling rule {modellingRule} to prototype {Log.Node(prototype)}");
        return modellingRule;
    }

    /// <summary>
    /// Serializes verification result by logging details about instances without modeling rules.
    /// <example>
    /// For example:
    /// <code>
    /// SerializeVerificationResult();
    /// </code>
    /// results in the log containing information about nodes lacking modeling rules.
    /// </example>
    /// </summary>
    /// <remarks>
    /// Clears the string builder before appending new entries for each iteration.
    /// Iterates through the collection of nodes without modeling rules, appending their names to the string builder with appropriate context.
    /// </remarks>
    private void SerializeVerificationResult()
    {
        stringBuilder.Clear();

        stringBuilder.AppendLine($"Number of instance declarations without modelling rules {nodesWithoutModellingRule.Count}");

        foreach (var node in nodesWithoutModellingRule)
            stringBuilder.AppendLine($"Missing modelling rule on node {Log.Node(node)}");
    }

    /// <summary>
    /// Recursively visits each subtype of the given node and its instances.
    /// </summary>
    /// <param name="type">The node to visit.</param>
    /// <remarks>
    /// Subtypes are visited first, followed by their instances.
    /// Instances are verified before visiting subtypes.
    /// </remarks>
    private void VisitType(IUANode type)
    {
        var subtypes = type.Refs.GetNodes(OpcUa.ReferenceTypes.HasSubtype, false);
        var instanceDeclarations = type.Children.Except(subtypes);

        VerifyInstanceDeclarations(instanceDeclarations);

        foreach (var subtype in subtypes)
            VisitType(subtype);
    }

    /// <summary>
    /// This method iterates through each node declaration and verifies its instances within their children nodes.
    /// It finds duplicated nodes across all declarations and calls itself recursively for each child's instances.
    /// </summary>
    /// <param name="instanceDeclarations">An enumerable collection of IUANode representing different node declarations.</param>
    /// <remarks>
    /// If an instance declaration contains duplicate nodes, it throws a System.ArgumentNullException indicating that multiple nodes with the same identifier were found.
    /// </remarks>
    private void VerifyInstanceDeclarations(IEnumerable<IUANode> instanceDeclarations)
    {
        foreach (var instanceDeclaration in instanceDeclarations)
            VerifyInstanceDeclaration(instanceDeclaration);
    }

    /// <summary>
    /// This method verifies the instance declaration by checking for specific conditions and adding nodes without modelling rule if necessary.
    /// <example>
    /// For example:
    /// <code>
    /// VerifyInstanceDeclaration(new IUANode());
    /// </code>
    /// would call the method with an instance node and perform its verification steps.
    /// </example>
    /// </summary>
    /// <param name="instanceDeclaration">The instance declaration to be verified.</param>
    /// <remarks>
    /// The method checks for three types of declarations: PairsOfConverter, NamingRule, and TagImporter. If none of these are found, it proceeds to check if the instance declaration should be fixed.
    /// If any of these conditions apply, the method adds the instance declaration to a list of nodes without a modelling rule.
    /// It then recursively calls itself on the children of the current instance declaration.
    /// </remarks>
    private void VerifyInstanceDeclaration(IUANode instanceDeclaration)
    {
        if (IsPairsOfConverter(instanceDeclaration))
            return;

        if (IsNamingRule(instanceDeclaration))
            return;

        if (IsTagImporter(instanceDeclaration))
            return;

        if (ShouldBeFixed(instanceDeclaration))
            nodesWithoutModellingRule.Add(instanceDeclaration);

        VerifyInstanceDeclarations(instanceDeclaration.Children);
    }

    /// <summary>
    /// This method checks if an instance declaration represents a Pairs converter.
    /// It verifies that the browse name is "Pairs" and ensures the owning node's class is either Object or ObjectType.
    /// Additionally, it confirms whether the owning object or objectType has the correct type as Converter.
    /// Returns true if all conditions are met, otherwise false.
    /// </summary>
    /// <param name="instanceDeclaration">The instance declaration to check.</param>
    /// <returns>
    /// A boolean indicating whether the instance declaration represents a valid Pairs converter.
    /// </returns>
    private bool IsPairsOfConverter(IUANode instanceDeclaration)
    {
        if (instanceDeclaration.BrowseName != "Pairs")
            return false;

        var ownerNode = instanceDeclaration.Owner;

        if (ownerNode.NodeClass != NodeClass.Object &&
            ownerNode.NodeClass != NodeClass.ObjectType)
            return false;

        if (ownerNode.NodeClass == NodeClass.Object)
        {
            var owner = (IUAObject)ownerNode;
            if (!owner.IsInstanceOf(FTOptix.CoreBase.ObjectTypes.Converter))
                return false;
        }

        if (ownerNode.NodeClass == NodeClass.ObjectType)
        {
            var owner = (IUAObjectType)ownerNode;
            if (!owner.IsSubTypeOf(FTOptix.CoreBase.ObjectTypes.Converter))
                return false;
        }

        return true;
    }

    /// <summary>
    /// This method checks if the given node has either "OutputArguments" or "InputArguments" as its qualified browse name.
    /// <example>
    /// For instance:
    /// <code>
    /// bool isValid = IsInputOrOutputArgument(node);
    /// </code>
    /// would return true if the node's qualified browse name matches either "OutputArguments" or "InputArguments".
    /// </example>
    /// </summary>
    /// <param name="node">The node to check.</param>
    /// <returns>A boolean indicating whether the node has "OutputArguments" or "InputArguments" as its qualified browse name.</returns>
    /// <remarks>
    /// The method considers namespaces when determining the validity of the qualified browse name.
    /// </remarks>
    private bool IsInputOrOutputArgument(IUANode node)
    {
        if (node.QualifiedBrowseName.NamespaceIndex != 0)
            return false;

        return node.QualifiedBrowseName.Name == "OutputArguments" || node.QualifiedBrowseName.Name == "InputArguments";
    }

    /// <summary>
    /// This method checks if a given node matches the naming rule criteria.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = IsNamingRule(node);
    /// </code>
    /// will return true if the provided node has a qualified browse name with namespace index 2 and name "NamingRule", otherwise false.
    /// </example>
    /// </summary>
    /// <param name="node">The node to check against the naming rule.</param>
    /// <returns>
    /// A boolean indicating whether the node matches the naming rule criteria.
    /// </returns>
    private bool IsNamingRule(IUANode node)
    {
        return node.QualifiedBrowseName.NamespaceIndex == 2 && node.QualifiedBrowseName.Name == "NamingRule";
    }

    /// <summary>
    /// Determines whether the given node belongs to the specified tag importer object type.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = IsTagImporter(node);
    /// </code>
    /// results in <c>result</c> being true if the node matches the tag importer object type, otherwise false.
    /// </example>
    /// </summary>
    /// <param name="node">The node to check.</param>
    /// <returns>
    /// A boolean indicating whether the node belongs to the specified tag importer object type.
    /// </returns>
    /// <remarks>
    /// The method checks if the node's class matches the specified object type and then verifies that it is an instance of the given node ID.
    /// </remarks>
    private bool IsTagImporter(IUANode node)
    {
        if (tagImporterObjectType == null)
            return false;

        if (node.NodeClass != NodeClass.Object)
            return false;

        var obj = (IUAObject)node;
        return obj.IsInstanceOf(tagImporterObjectType.NodeId);
    }

    /// <summary>
    /// This method checks if an instance declaration meets certain criteria related to naming rules.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = ShouldBeFixed(new IUANode());
    /// </code>
    /// results in <c>result</c>'s having the value true or false based on the conditions met.
    /// </example>
    /// </summary>
    /// <param name="instanceDeclaration">The instance declaration to check.</param>
    /// <returns>
    /// A boolean value indicating whether the instance declaration meets the specified criteria.
    /// </returns>
    private bool ShouldBeFixed(IUANode instanceDeclaration)
    {
        if (IsInputOrOutputArgument(instanceDeclaration) &&
            instanceDeclaration.ModellingRule == NamingRuleType.None &&
            instanceDeclaration.Owner.ModellingRule == NamingRuleType.Mandatory)
        {
            return true;
        }

        return instanceDeclaration.ModellingRule == NamingRuleType.None;
    }

    private List<IUANode> nodesWithoutModellingRule;
    private readonly IContext context;
    private readonly StringBuilder stringBuilder = new StringBuilder();
    private readonly IUAObjectType tagImporterObjectType;
}

public class PrototypeVerifier
{
    /// <summary>
    /// Verifies that all prototypes match with their respective nodes recursively.
    /// If there are mismatches, it logs the number of mismatches; otherwise, it indicates no mismatches were found.
    /// </summary>
    /// <param name="prototypesToMatch_">A dictionary containing prototypes to be matched against nodes.</param>
    /// <returns>A string representation of the verification process or results.</returns>
    /// <remarks>
    /// - The method starts by clearing a string builder for output messages.
    /// - It then updates the prototypes to match dictionary passed as an argument.
    /// - It calls a recursive function named `VerifyPrototypeRecursive` on the current project's node.
    /// - After the recursion completes, it checks if any prototype mismatch was detected.
    /// - If mismatches exist, it appends the count to the string builder and logs this information.
    /// - If no mismatches are found, it logs a message indicating so.
    /// - Finally, it returns the accumulated messages from the string builder.
    /// </remarks>
    public string VerifyPrototypes(Dictionary<IUANode, IUANode> prototypesToMatch_)
    {
        stringBuilder.Clear();
        prototypesToMatch = prototypesToMatch_;
        numberOfPrototypeMismatch = 0;

        VerifyPrototypeRecursive(Project.Current);

        if (numberOfPrototypeMismatch > 0)
            stringBuilder.AppendLine($"Number of prototype mismatch: {numberOfPrototypeMismatch}");
        else
            stringBuilder.AppendLine("No prototype mismatch found");

        return stringBuilder.ToString();
    }

    /// <summary>
    /// This method checks if there are any variables to be materialized by the node.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = SomethingToOptimize();
    /// </code>
    /// results in <c>result</c> being true if there are variables to be materialized, otherwise false.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are variables to be materialized by the node.
    /// </returns>
    /// <remarks>
    /// The method compares the count of variables to be materialized with zero.
    /// If the count is non-zero, it returns true; otherwise, it returns false.
    /// </remarks>
    public bool SomethingToOptimize()
    {
        return numberOfPrototypeMismatch != 0;
    }

    /// <summary>
    /// This method recursively verifies the prototype of each node in an object graph.
    /// If a node is an instance of IUANode and it's not an object or variable, it calls VerifyPrototype on that node.
    /// Then, for each child node, it recursively calls VerifyPrototypeRecursive.
    /// </summary>
    /// <param name="node">The node to verify the prototype for.</param>
    /// <remarks>
    /// - If the node is an object or variable, no further verification is performed as they are considered prototypes.
    /// - The method handles recursive calls by checking if the current node is an IUANode before proceeding with the recursion.
    /// - It ensures that all children of the node are also verified recursively.
    /// </remarks>
    private void VerifyPrototypeRecursive(IUANode node)
    {
        if (node.IsObjectOrVariable())
            VerifyPrototype(node);

        foreach (var childNode in node.Children)
            VerifyPrototypeRecursive(childNode);
    }

    /// <summary>
    /// Verifies that each node's prototype matches its actual prototype.
    /// If there is no matching prototype for a given node, an error message is logged.
    /// The method iterates through all nodes' prototypes and compares them with their computed ones.
    /// A mismatch is recorded along with details about the node and the prototypes involved.
    /// </summary>
    /// <param name="node">The node whose prototype is being verified.</param>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// VerifyPrototype(new Node());
    /// </code>
    /// Logs an error message if a node is not found in the computedPrototypes map.
    /// </remarks>
    private void VerifyPrototype(IUANode node)
    {
        if (!prototypesToMatch.ContainsKey(node))
        {
            Log.Error($"Node not found in the computedPrototypes map ({Log.Node(node)})");
            return;
        }

        var computedPrototype = prototypesToMatch[node];
        var currentPrototype = node.GetPrototype();

        if (computedPrototype != currentPrototype)
        {
            ++numberOfPrototypeMismatch;

            stringBuilder.AppendLine($"Prototype mismatch {numberOfPrototypeMismatch}" +
                        $"\r\nnode                 {Log.Node(node)}" +
                        $"\r\ncomputed prototype   {(computedPrototype != null ? Log.Node(computedPrototype) : "null")}" +
                        $"\r\ncurrent prototype    {(currentPrototype != null ? Log.Node(currentPrototype) : "null")}");
        }
    }

    private readonly StringBuilder stringBuilder = new StringBuilder();
    private Dictionary<IUANode, IUANode> prototypesToMatch;
    private int numberOfPrototypeMismatch;
}

public class PrototypeOptimizer
{
    /// <summary>
    /// This method applies the provided prototype dictionary to fix node prototypes.
    /// <example>
    /// For example:
    /// <code>
    /// var prototypesToFix = new Dictionary<IUANode, IUANode>
    /// {
    ///     {new NodeA(), new NodeB()},
    ///     {new NodeC(), new NodeD()}
    /// };
    /// FixPrototypes(prototypesToFix);
    /// </code>
    /// The nodes with matching keys will be replaced by their corresponding values from the dictionary.
    /// </example>
    /// </summary>
    /// <param name="prototypesToApply">Dictionary containing nodes to apply as prototypes.</param>
    public void FixPrototypes(Dictionary<IUANode, IUANode> prototypesToApply)
    {
        foreach (var item in prototypesToApply)
            SetPrototype(item.Key, item.Value);
    }

    /// <summary>
    /// This method sets the prototype for a given node based on its type.
    /// If the node is an instance of IUAObject, it calls SetObjectPrototype with the object as argument.
    /// If the node is an instance of IUAVariable, it calls SetVariablePrototype with the variable as argument.
    /// </summary>
    /// <param name="node">The node whose prototype needs to be set.</param>
    /// <param name="prototype">The prototype to be set for the node.</param>
    private void SetPrototype(IUANode node, IUANode prototype)
    {
        if (node is IUAObject obj)
            SetObjectPrototype(obj, prototype);
        else if (node is IUAVariable var)
            SetVariablePrototype(var, prototype);
    }

    /// <summary>
    /// Sets the object's prototype based on the provided IUANode.
    /// If the prototype is null, sets the object's Prototype property to null.
    /// Otherwise, checks if it's an instance of IUAObject and assigns its Prototype property accordingly.
    /// Logs an error message if there's a class mismatch between the object's NodeClass and the prototype's NodeClass.
    /// </summary>
    /// <param name="obj">The object whose prototype needs to be set.</param>
    /// <param name="prototype">The prototype node to use for setting the object's prototype.</param>
    private void SetObjectPrototype(IUAObject obj, IUANode prototype)
    {
        if (prototype == null)
        {
            obj.Prototype = null;
            return;
        }

        if (prototype is IUAObject prototypeObj)
            obj.Prototype = prototypeObj;
        else
            Log.Error($"Prototype node class mismatch" +
                      $"\r\nnode      {obj.NodeClass}\t{Log.Node(obj)}" +
                      $"\r\nprototype {prototype.NodeClass}\t{Log.Node(prototype)}");
    }

    /// <summary>
    /// Sets the Prototype property of an IUAVariable instance based on the provided prototype node.
    /// If the prototype is null, sets the variable's Prototype property to null.
    /// Otherwise, checks if the prototype is an instance of IUAVariable and assigns it to the variable's Prototype property.
    /// If the prototype does not match the expected type, logs an error message detailing the mismatch.
    /// </summary>
    /// <param name="var">The IUAVariable instance whose Prototype property needs to be set.</param>
    /// <param name="prototype">The prototype node that will be used to set the variable's Prototype property.</param>
    private void SetVariablePrototype(IUAVariable var, IUANode prototype)
    {
        if (prototype == null)
        {
            var.Prototype = null;
            return;
        }

        if (prototype is IUAVariable prototypeVar)
            var.Prototype = prototypeVar;
        else
            Log.Error($"Prototype node class mismatch" +
                      $"\r\nnode      {var.NodeClass}\t{Log.Node(var)}" +
                      $"\r\nprototype {prototype.NodeClass}\t{Log.Node(prototype)}");
    }
}

public class PrototypeAnalyzer : ProjectAnalyzer
{
    /// <summary>
    /// Initializes an instance of PrototypeAnalyzer by creating a prototype computer and computing prototypes.
    /// <example>
    /// For example:
    /// <code>
    /// PrototypeAnalyzer analyzer = new PrototypeAnalyzer();
    /// </code>
    /// will initialize an analyzer object ready for use.
    /// </example>
    /// </summary>
    /// <returns>
    /// An initialized instance of PrototypeAnalyzer.
    /// </returns>
    public PrototypeAnalyzer()
    {
        var computer = new PrototypeComputer();
        computedPrototypes = computer.ComputePrototypes();

        verifier = new PrototypeVerifier();
        optimizer = new PrototypeOptimizer();
    }

    /// <summary>
    /// This method returns the analysis name for data item templates.
    /// <example>
    /// For example:
    /// <code>
    /// string analysisName = AnalysisName();
    /// </code>
    /// results in <c>analysisName</c> containing the text "Data item templates".
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the analysis name for data item templates.
    /// </returns>
    public string AnalysisName()
    {
        return "Inheritance graph";
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        return report;
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {

        optimizer.FixPrototypes(computedPrototypes);
    }

    /// <summary>
    /// Determines whether there are items to optimize based on the count of data item templates that need optimization.
    /// <example>
    /// For example:
    /// <code>
    /// bool hasOptimization = HasSomethingToOptimize();
    /// </code>
    /// will return true if there are data item templates to be optimized.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are items to optimize (true if there are data item templates to be optimized).
    /// </returns>
    public bool HasSomethingToOptimize()
    {
        return verifier.SomethingToOptimize();
    }

    /// <summary>
    /// The Verify method initializes a list of IUINode objects and then calls the respective verification functions for Report Data Item Templates and UIData Item Templates.
    /// </summary>
    /// <remarks>
    /// Initializes a list of IUINode objects.
    /// Calls the VerifyReportDataItemTemplates function.
    /// Calls the VerifyUIDataItemTemplates function.
    /// </remarks>
    public void Verify()
    {
        report = verifier.VerifyPrototypes(computedPrototypes);
    }

    private string report;
    private readonly PrototypeVerifier verifier;
    private readonly PrototypeOptimizer optimizer;
    private readonly Dictionary<IUANode, IUANode> computedPrototypes;
}

public class DynamicLinkModeAnalyzer : ProjectAnalyzer
{
    /// <summary>
    /// Initializes a new instance of the DynamicLinkModeAnalyzer class with the provided context.
    /// </summary>
    /// <param name="context">The context object for the analyzer.</param>
    /// <remarks>
    /// The constructor sets up the analyzer by assigning the given context object to the property 'context'.
    /// It is intended to be used as part of an initialization process where the context object contains necessary information or settings for the analysis.
    /// </remarks>
    public DynamicLinkModeAnalyzer(IContext context_)
    {
        context = context_;
    }

    /// <summary>
    /// This method returns the analysis name for data item templates.
    /// <example>
    /// For example:
    /// <code>
    /// string analysisName = AnalysisName();
    /// </code>
    /// results in <c>analysisName</c> containing the text "Data item templates".
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the analysis name for data item templates.
    /// </returns>
    public string AnalysisName()
    {
        return "Dynamic link modes";
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        return report;
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {
        StringBuilder stringBuilder = new StringBuilder();
        Dictionary<IUAVariable, IUAVariable> modeVariablePrototypes = new Dictionary<IUAVariable, IUAVariable>();
        List<IUAVariable> unnecessaryModeVariables = new List<IUAVariable>();

        var dynamicLinkType = context.GetVariableType(FTOptix.CoreBase.VariableTypes.DynamicLink);
        var dynamicLinkInstances = dynamicLinkType.InverseRefs.GetNodes(OpcUa.ReferenceTypes.HasTypeDefinition, false);

        foreach (var dynamicLinkInstance in dynamicLinkInstances)
        {
            var modeVariable = dynamicLinkInstance.Get<IUAVariable>("Mode");
            if (modeVariable == null)
                continue;

            if (IsUnnecessaryModeVariable(modeVariable))
                unnecessaryModeVariables.Add(modeVariable);

            modeVariablePrototypes.Add(modeVariable, modeVariable.Prototype);
        }

        stringBuilder.AppendLine($"Number of unncessary Mode variables: {unnecessaryModeVariables.Count}");

        int prototypeChangeCount = 0;

        foreach (var dynamicLinkInstance in dynamicLinkInstances)
        {
            var modeVariable = dynamicLinkInstance.Get<IUAVariable>("Mode");
            if (modeVariable == null)
                continue;

            if (unnecessaryModeVariables.Contains(modeVariable))
                continue;

            var currentPrototype = modeVariable.Prototype;

            while (true)
            {
                if (!unnecessaryModeVariables.Contains(currentPrototype))
                    break;

                currentPrototype = modeVariablePrototypes[currentPrototype];
            }

            if (modeVariable.Prototype != currentPrototype)
            {
                stringBuilder.AppendLine($"Change prototype {prototypeChangeCount}" +
                         $"\r\nmode variable   {Log.Node(modeVariable)}" +
                         $"\r\nold prototype   {(modeVariable.Prototype != null ? Log.Node(modeVariable.Prototype) : "null")}" +
                         $"\r\nnew prototype   {Log.Node(currentPrototype)}");

                modeVariable.Prototype = currentPrototype;
                ++prototypeChangeCount;
            }
        }

        stringBuilder.AppendLine($"Number of prototype changes: {prototypeChangeCount}");

        foreach (var modeVariable in unnecessaryModeVariables)
        {
            stringBuilder.AppendLine($"Mode variable removed: {Log.Node(modeVariable)}");
            modeVariable.Delete();
        }

        report = stringBuilder.ToString();
    }

    /// <summary>
    /// The Verify method initializes a list of IUINode objects and then calls the respective verification functions for Report Data Item Templates and UIData Item Templates.
    /// </summary>
    /// <remarks>
    /// Initializes a list of IUINode objects.
    /// Calls the VerifyReportDataItemTemplates function.
    /// Calls the VerifyUIDataItemTemplates function.
    /// </remarks>
    public void Verify()
    {
        somethingToOptimize = false;
        StringBuilder stringBuilder = new StringBuilder();
        var dynamicLinkType = context.GetVariableType(FTOptix.CoreBase.VariableTypes.DynamicLink);
        var dynamicLinkInstances = dynamicLinkType.InverseRefs.GetNodes(OpcUa.ReferenceTypes.HasTypeDefinition, false);
        List<IUAVariable> unnecessaryModeVariables = new List<IUAVariable>();

        foreach (var dynamicLinkInstance in dynamicLinkInstances)
        {
            var modeVariable = dynamicLinkInstance.Get<IUAVariable>("Mode");
            if (modeVariable == null)
                continue;

            if (IsUnnecessaryModeVariable(modeVariable))
            {
                if (!somethingToOptimize)
                    somethingToOptimize = true;

                unnecessaryModeVariables.Add(modeVariable);
            }
        }

        stringBuilder.AppendLine($"Number of unnecessary Mode variables: {unnecessaryModeVariables.Count}");
        stringBuilder.AppendLine("Unnecessary Mode variables:");
        foreach (var modeVariable in unnecessaryModeVariables)
            stringBuilder.AppendLine($"{Log.Node(modeVariable)}");

        report = stringBuilder.ToString();
    }

    /// <summary>
    /// Determines whether there are items to optimize based on the count of data item templates that need optimization.
    /// <example>
    /// For example:
    /// <code>
    /// bool hasOptimization = HasSomethingToOptimize();
    /// </code>
    /// will return true if there are data item templates to be optimized.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are items to optimize (true if there are data item templates to be optimized).
    /// </returns>
    public bool HasSomethingToOptimize()
    {
        return somethingToOptimize;
    }

    /// <summary>
    /// This method checks whether the provided variable's current mode matches its prototype mode.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = IsUnnecessaryModeVariable(myVariable);
    /// </code>
    /// will return true if the variable's mode equals its prototype mode; otherwise, it returns false.
    /// </example>
    /// </summary>
    /// <param name="modeVariable">The variable whose mode needs to be checked against its prototype.</param>
    /// <returns>
    /// A boolean value indicating whether the variable's mode is equal to its prototype mode.
    /// </returns>
    private bool IsUnnecessaryModeVariable(IUAVariable modeVariable)
    {
        if (modeVariable.Prototype == null)
            return false;

        var mode = (int)modeVariable.Value.Value;
        var prototypeMode = (int)modeVariable.Prototype.Value.Value;
        return mode == prototypeMode;
    }

    private bool somethingToOptimize = false;
    private readonly IContext context;
    private string report;
}

public class ReadWriteModeAnalyzer : ProjectAnalyzer
{
    /// <summary>
    /// Initializes the ReadWriteModeAnalyzer with the provided context.
    /// <example>
    /// For example:
    /// <code>
    /// ReadWriteModeAnalyzer analyzer = new ReadWriteModeAnalyzer(new Context());
    /// </code>
    /// results in <c>analyzer</c> having been initialized with the specified context.
    /// </example>
    /// </summary>
    /// <param name="context">The context to initialize the analyzer with.</param>
    public ReadWriteModeAnalyzer(IContext context_)
    {
        context = context_;
    }

    /// <summary>
    /// This method returns the analysis name for data item templates.
    /// <example>
    /// For example:
    /// <code>
    /// string analysisName = AnalysisName();
    /// </code>
    /// results in <c>analysisName</c> containing the text "Data item templates".
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the analysis name for data item templates.
    /// </returns>
    public string AnalysisName()
    {
        return "Read/write dynamic link and converter modes";
    }

    /// <summary>
    /// Generates an analysis report based on the count and details of DataItemTemplates to be optimized.
    /// If no DataItemTemplates are found to optimize, it returns a message indicating so.
    /// Otherwise, it constructs a report listing each DataItemTemplate with its unique identifier.
    /// </summary>
    /// <returns>A string containing the formatted report.</returns>
    /// <remarks>
    /// The report includes the total count of DataItemTemplates to be optimized and lists each one individually,
    /// along with their unique identifiers.
    /// </remarks>
    public string GetAnalysisReport()
    {
        return report;
    }

    /// <summary>
    /// Determines whether there are items to optimize based on the count of data item templates that need optimization.
    /// <example>
    /// For example:
    /// <code>
    /// bool hasOptimization = HasSomethingToOptimize();
    /// </code>
    /// will return true if there are data item templates to be optimized.
    /// </example>
    /// </summary>
    /// <returns>
    /// A boolean indicating whether there are items to optimize (true if there are data item templates to be optimized).
    /// </returns>
    public bool HasSomethingToOptimize()
    {
        return somethingToOptimize;
    }

    /// <summary>
    /// Optimizes the qualified browse names for data item templates by setting them based on the provided namespace index and template name.
    /// </summary>
    /// <remarks>
    /// The method iterates through each data item template in the list `dataItemTemplatesToBeOptimized`, sets its `QualifiedName` property to a new instance constructed from the given namespace index and template name, and then assigns this new `QualifiedName` back to the original template object.
    /// </remarks>
    public void Optimize()
    {
        StringBuilder stringBuilder = new StringBuilder();
        List<IUAVariable> inconsistentModeVariables = new List<IUAVariable>();

        var converterType = context.GetObjectType(FTOptix.CoreBase.ObjectTypes.Converter);
        var converterInstances = GetInstancesOfTypeRecursive(converterType).OfType<IUAObject>();

        foreach (var converter in converterInstances)
        {
            var modeVariable = converter.Get<IUAVariable>("Mode");
            if (modeVariable == null)
                continue;

            if (IsInconsistentConverterReadWriteModeVariable(modeVariable, converter))
                inconsistentModeVariables.Add(modeVariable);
        }

        var dynamicLinkType = context.GetVariableType(FTOptix.CoreBase.VariableTypes.DynamicLink);
        var dynamicLinkInstances = dynamicLinkType.InverseRefs.GetNodes(OpcUa.ReferenceTypes.HasTypeDefinition, false).OfType<IUAVariable>();

        foreach (var dynamicLink in dynamicLinkInstances)
        {
            var modeVariable = dynamicLink.Get<IUAVariable>("Mode");
            if (modeVariable == null)
                continue;

            if (IsInconsistentDynamicLinkReadWriteModeVariable(modeVariable, dynamicLink))
                inconsistentModeVariables.Add(modeVariable);
        }

        stringBuilder.AppendLine($"Number of inconsistent read/write Mode variables: {inconsistentModeVariables.Count}");

        foreach (var modeVariable in inconsistentModeVariables)
        {
            stringBuilder.AppendLine($"Inconsistent Mode variable reset to read: {Log.Node(modeVariable)}");
            modeVariable.Value = (int)DynamicLinkMode.Read;
        }

        report = stringBuilder.ToString();
    }

    /// <summary>
    /// The Verify method initializes a list of IUINode objects and then calls the respective verification functions for Report Data Item Templates and UIData Item Templates.
    /// </summary>
    /// <remarks>
    /// Initializes a list of IUINode objects.
    /// Calls the VerifyReportDataItemTemplates function.
    /// Calls the VerifyUIDataItemTemplates function.
    /// </remarks>
    public void Verify()
    {
        somethingToOptimize = false;
        StringBuilder stringBuilder = new StringBuilder();
        List<IUAVariable> inconsistentModeVariables = new List<IUAVariable>();
        convertersWithModeChangedToRead = new HashSet<IUAObject>();

        var converterType = context.GetObjectType(FTOptix.CoreBase.ObjectTypes.Converter);
        var converterInstances = GetInstancesOfTypeRecursive(converterType).OfType<IUAObject>();

        foreach (var converter in converterInstances)
        {
            var modeVariable = converter.Get<IUAVariable>("Mode");
            if (modeVariable == null)
                continue;

            if (IsInconsistentConverterReadWriteModeVariable(modeVariable, converter))
            {
                if (!somethingToOptimize)
                    somethingToOptimize = true;

                inconsistentModeVariables.Add(modeVariable);
                convertersWithModeChangedToRead.Add(converter);
            }
        }

        var dynamicLinkType = context.GetVariableType(FTOptix.CoreBase.VariableTypes.DynamicLink);
        var dynamicLinkInstances = dynamicLinkType.InverseRefs.GetNodes(OpcUa.ReferenceTypes.HasTypeDefinition, false).OfType<IUAVariable>();

        foreach (var dynamicLink in dynamicLinkInstances)
        {
            var modeVariable = dynamicLink.Get<IUAVariable>("Mode");
            if (modeVariable == null)
                continue;

            if (IsInconsistentDynamicLinkReadWriteModeVariable(modeVariable, dynamicLink))
            {
                if (!somethingToOptimize)
                    somethingToOptimize = true;

                inconsistentModeVariables.Add(modeVariable);
            }
        }

        stringBuilder.AppendLine($"Number of inconsistent read/write Mode variables: {inconsistentModeVariables.Count}");
        stringBuilder.AppendLine("Inconsistent read/write Mode variables:");
        foreach (var modeVariable in inconsistentModeVariables)
            stringBuilder.AppendLine($"{Log.Node(modeVariable)}");

        report = stringBuilder.ToString();
    }

    /// <summary>
    /// This method recursively retrieves all instances of a specified type from an inverse reference node.
    /// It includes both direct matches and subclasses.
    /// </summary>
    /// <param name="typeNode">The root node representing the type definition or subclass.</param>
    /// <returns>A list of nodes that match the specified type or its subclasses.</returns>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// var instanceList = GetInstancesOfTypeRecursive(typeNode);
    /// </code>
    /// Will collect all UANodes matching the given type or its subtypes.
    /// </remarks>
    private List<IUANode> GetInstancesOfTypeRecursive(IUANode typeNode)
    {
        var result = typeNode.InverseRefs.GetNodes(OpcUa.ReferenceTypes.HasTypeDefinition, false).ToList();

        var subtypes = typeNode.Refs.GetNodes(OpcUa.ReferenceTypes.HasSubtype, false);
        foreach (var subtype in subtypes)
            result.AddRange(GetInstancesOfTypeRecursive(subtype));

        return result;
    }

    /// <summary>
    /// Determines whether the given dynamic link read-write mode variable indicates an inconsistent state with its parent variable's converter.
    /// <example>
    /// For example:
    /// <code>
    /// bool isInconsistent = IsInconsistentDynamicLinkReadWriteModeVariable(dynamicLinkModeVar, dynamicLink);
    /// </code>
    /// results in <c>isInconsistent</c>'s having a boolean value indicating inconsistency.
    /// </example>
    /// </summary>
    /// <param name="modeVariable">The variable representing the dynamic link mode.</param>
    /// <param name="dynamicLink">The dynamic link whose mode needs to be checked.</param>
    /// <returns>
    /// A boolean value indicating whether the dynamic link read-write mode variable is inconsistent with its parent variable's converter.
    /// </returns>
    /// <remarks>
    /// The method checks if the dynamic link's mode is not read-write, then verifies that the parent variable is either a converter source or parameter.
    /// It also ensures that no converters have their mode changed to read before returning true for inconsistency.
    /// </remarks>
    private bool IsInconsistentDynamicLinkReadWriteModeVariable(IUAVariable modeVariable, IUAVariable dynamicLink)
    {
        var mode = (DynamicLinkMode)(int)modeVariable.Value.Value;
        if (mode != DynamicLinkMode.ReadWrite)
            return false;

        var parentVariable = dynamicLink.Owner as IUAVariable;
        if (parentVariable == null)
            return false;

        if (!IsConverterSource(parentVariable) && !IsConverterParameter(parentVariable))
            return false;

        var converter = (IUAObject)parentVariable.Owner;
        if (convertersWithModeChangedToRead.Contains(converter))
            return true;

        var converterMode = (DynamicLinkMode)(int)converter.GetOptionalVariableValue("Mode").Value;
        return converterMode == DynamicLinkMode.Read;
    }

    /// <summary>
    /// Determines if the given UA Variable has a source reference.
    /// </summary>
    /// <param name="variable">The UA Variable to check.</param>
    /// <returns>
    /// Returns true if the variable has a source reference, otherwise false.
    /// </returns>
    private bool IsConverterSource(IUAVariable variable)
    {
        return variable.InverseRefs.GetNode(FTOptix.CoreBase.ReferenceTypes.HasSource, false) != null;
    }

    /// <summary>
    /// This method checks if the given IUAVariable has a parameter reference.
    /// <example>
    /// For example:
    /// <code>
    /// bool result = IsConverterParameter(myVariable);
    /// </code>
    /// results in <c>result</c>'s being true if the variable has a parameter reference, otherwise false.
    /// </example>
    /// </summary>
    /// <param name="variable">The variable to check.</param>
    /// <returns>
    /// A boolean indicating whether the variable has a parameter reference.
    /// </returns>
    private bool IsConverterParameter(IUAVariable variable)
    {
        return variable.InverseRefs.GetNode(FTOptix.CoreBase.ReferenceTypes.HasParameter, false) != null;
    }

    /// <summary>
    /// This method checks if a given variable's mode is read-write and if the converter is invertible.
    /// </summary>
    /// <param name="modeVariable">The variable whose mode needs to be checked.</param>
    /// <param name="converter">The converter to check for invertibility.</param>
    /// <returns>
    /// Returns true if the variable's mode is read-write and the converter is not invertible; otherwise, returns false.
    /// </returns>
    /// <remarks>
    /// The method converts the mode variable's value into an enum type before comparing it with DynamicLinkMode.ReadWrite.
    /// It also calls another method, IsInvertibleConverter, which determines whether the converter can be inverted.
    /// </remarks>
    private bool IsInconsistentConverterReadWriteModeVariable(IUAVariable modeVariable, IUAObject converter)
    {
        var mode = (DynamicLinkMode)(int)modeVariable.Value.Value;
        if (mode != DynamicLinkMode.ReadWrite)
            return false;

        return !IsInvertibleConverter(converter);
    }

    /// <summary>
    /// Determines whether the given IUAObject can be inverted based on its type and properties.
    /// </summary>
    /// <param name="converter">The object to check for invertibility.</param>
    /// <returns>
    /// Returns true if the converter is either an EU Converter or Linear Converter, or if it's a StringFormatter or ExpressionEvaluator.
    /// Otherwise, returns false.
    /// </returns>
    private bool IsInvertibleConverter(IUAObject converter)
    {
        var sources = converter.Refs.GetNodes(FTOptix.CoreBase.ReferenceTypes.HasSource, false);
        if (sources.Count == 0 || sources.Count > 1)
            return false;

        if (converter.IsInstanceOf(FTOptix.CoreBase.ObjectTypes.EUConverter) ||
            converter.IsInstanceOf(FTOptix.CoreBase.ObjectTypes.LinearConverter))
        {
            return true;
        }

        if (converter.IsInstanceOf(FTOptix.CoreBase.ObjectTypes.ValueMapConverter))
            return false;

        if (converter.IsInstanceOf(FTOptix.CoreBase.ObjectTypes.StringFormatter))
            return true;

        if (converter.IsInstanceOf(FTOptix.CoreBase.ObjectTypes.ExpressionEvaluator))
            return true;

        return false;
    }

    private bool somethingToOptimize = false;
    private readonly IContext context;
    private string report;
    private HashSet<IUAObject> convertersWithModeChangedToRead;
}

#endregion
public class ProjectOptimizer : BaseNetLogic
{
    /// <summary>
    /// Verifies whether all DataItemTemplates of DataGrids have the correct qualified name
    /// The output is written on OptimizationLogFilePath
    /// <example>
    /// For example:
    /// <code>
    /// Verify_1_DataItemTemplates();
    /// </code>
    /// results in no exception or warning log entry if all data item templates are verified successfully.
    /// </example>
    /// </summary>
    /// <remarks>
    /// Throws VerificationException if verification fails.
    /// </remarks>
    [ExportMethod]
    public void Verify_1_DataItemTemplates()
    {
        try
        {
            var analyzer = new DataItemTemplateAnalyzer(LogicObject.Context);
            AnalyzeProject(analyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning(ex.Message);
        }
    }

    /// <summary>
    /// Verifies whether all DataItemTemplates of DataGrids have the correct qualified name
    /// The changelog is written on OptimizationLogFilePath
    /// <example>
    /// For example:
    /// <code>
    /// Optimize_1_DataItemTemplates();
    /// </code>
    /// will optimize all data item templates within the project.
    /// </example>
    /// </summary>
    /// <remarks>
    /// This method optimizes data item templates based on the provided logic object context.
    /// </remarks>
    [ExportMethod]
    public void Optimize_1_DataItemTemplates()
    {
        var analyzer = new DataItemTemplateAnalyzer(LogicObject.Context);
        AnalyzeProject(analyzer, AnalysisType.Optimize);
    }

    /// <summary>
    /// Verifies if there are any duplicated properties in the project (same path and same BrowseName)
    /// The output is written on OptimizationLogFilePath
    /// <example>
    /// Throws VerificationException if there are more than two duplicated properties.
    /// </example>
    /// </summary>
    public void Verify_2_DuplicatedProperties()
    {
        try
        {
            var analyzer = new InstanceDeclarationAnalyzer(LogicObject.Context);
            AnalyzeProject(analyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning(ex.Message);
        }
    }

    /// <summary>
    /// Optimizes the project by removing any duplicated property (same path and same BrowseName)
    /// For each group of duplicated properties, only the first one is kept
    /// The changelog is written on OptimizationLogFilePath
    /// <example>
    /// For example:
    /// <code>
    /// Optimize_2_DuplicatedProperties();
    /// </code>
    /// The method will analyze the specified logic object's context for duplicate property instances.
    /// </example>
    /// </summary>
    /// <remarks>
    /// This optimization aims to reduce redundancy and improve performance by consolidating similar properties into fewer declarations.
    /// </remarks>
    /// <param name="analyzer">An instance of InstanceDeclarationAnalyzer used for analysis.</param>
    /// <param name="analysisType">Specifies the type of analysis (Optimize).</param>
    [ExportMethod]
    public void Optimize_2_DuplicatedProperties()
    {
        var analyzer = new InstanceDeclarationAnalyzer(LogicObject.Context);
        AnalyzeProject(analyzer, AnalysisType.Optimize);
    }

    /// <summary>
    /// Verifies whether there is any optional instance declaration inheriting a wrong value from its prototypes' chain
    /// The output is written on OptimizationLogFilePath
    /// <example>
    /// For example:
    /// <code>
    /// Verify_3_OptionalInstanceDeclarations();
    /// </code>
    /// results in logging an informational message if verification fails.
    /// </example>
    /// </summary>
    /// <param name="analyzer">The analyzer to be used for verifying the project.</param>
    /// <param name="analysisType">The type of analysis to perform.</param>
    [ExportMethod]
    public void Verify_3_OptionalInstanceDeclarations()
    {
        try
        {
            var analyzer = new OptionalInstanceDeclarationAnalyzer();
            AnalyzeProject(analyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning(ex.Message);
        }
    }

    /// <summary>
    /// Optimizes the project by materializing optional instance declarations inheriting a wrong value from their prototypes' chain
    /// and by restoring their correct value
    /// The changelog is written on OptimizationLogFilePath
    /// <example>
    /// For example:
    /// <code>
    /// Optimize_3_OptionalInstanceDeclarations();
    /// </code>
    /// will initialize the analyzer with the specified type of optimization.
    /// </example>
    /// </summary>
    /// <remarks>
    /// Initializes the optional instance declaration analyzer for the given type of optimization.
    /// </remarks>
    /// <param name="analyzer">The analyzer instance to be used for optimization.</param>
    /// <param name="analysisType">The type of analysis to perform (e.g., Optimize).</param>
    [ExportMethod]
    public void Optimize_3_OptionalInstanceDeclarations()
    {
        var analyzer = new OptionalInstanceDeclarationAnalyzer();
        AnalyzeProject(analyzer, AnalysisType.Optimize);
    }

    /// <summary>
    /// Verifies whether there is any error in the inheritance graph (prototypes' chain)
    /// The output is written on OptimizationLogFilePath
    /// </summary>
    /// <remarks>
    /// It catches any VerificationException that might occur during the analysis process,
    /// logging a warning if one is detected.
    /// </remarks>
    /// <param name="analyzer">The analyzer object used for verification.</param>
    /// <param name="analysisType">The type of analysis to perform.</param>
    [ExportMethod]
    public void Verify_4_InheritanceGraph()
    {
        try
        {
            var analyzer = new PrototypeAnalyzer();
            AnalyzeProject(analyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning(ex.Message);
        }
    }

    /// <summary>
    /// Optimizes the project by restoring the correct inheritance hierarchy (prototypes' chain)
    /// The changelog is written on OptimizationLogFilePath
    /// </summary>
    /// <param name="analyzer">The analyzer instance to be used for analysis.</param>
    /// <param name="analysisType">The type of analysis to perform (optimize).</param>
    [ExportMethod]
    public void Optimize_4_InheritanceGraph()
    {
        var analyzer = new PrototypeAnalyzer();
        AnalyzeProject(analyzer, AnalysisType.Optimize);
    }

    /// <summary>
    /// Verifies whether there is any instance declaration without modelling rule
    /// The output is written on OptimizationLogFilePath
    /// </summary>
    /// <param name="analyzer">The ModellingRuleAnalyzer instance for verification.</param>
    /// <param name="analysisType">The type of analysis to perform (e.g., Verify).</param>
    [ExportMethod]
    public void Verify_5_ModellingRules()
    {
        try
        {
            var analyzer = new ModellingRuleAnalyzer(LogicObject.Context);
            AnalyzeProject(analyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning(ex.Message);
        }
    }

    /// <summary>
    /// Optimizes the project by setting the modelling rule to instance declarations without it
    /// To chose the right modelling rule the prototypes' chain is used
    /// The changelog is written on OptimizationLogFilePath
    /// </summary>
    /// <param name="analyzer">The analyzer object to be used for analysis.</param>
    /// <param name="analysisType">The type of analysis to perform (Optimize).</param>
    [ExportMethod]
    public void Optimize_5_ModellingRules()
    {
        var analyzer = new ModellingRuleAnalyzer(LogicObject.Context);
        AnalyzeProject(analyzer, AnalysisType.Optimize);
    }

    /// <summary>
    /// Verifies whether there is any inconsistent read/write Mode property of a dynamic link or a converter
    /// The output is written on OptimizationLogFilePath
    /// </summary>
    [ExportMethod]
    public void Verify_6_ReadWriteModes()
    {
        try
        {
            var analyzer = new ReadWriteModeAnalyzer(LogicObject.Context);
            AnalyzeProject(analyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning(ex.Message);
        }
    }

    /// <summary>
    /// Optimizes the project by removing inconsistent read/write Mode properties of dynamic links and converters
    /// The changelog is written on OptimizationLogFilePath
    /// </summary>
    /// <param name="analyzer">An instance of ReadWriteModeAnalyzer.</param>
    /// <param name="analysisType">Specifies the type of analysis to perform (Optimize).</param>
    [ExportMethod]
    public void Optimize_6_ReadWriteModes()
    {
        var analyzer = new ReadWriteModeAnalyzer(LogicObject.Context);
        AnalyzeProject(analyzer, AnalysisType.Optimize);
    }

    /// <summary>
    /// Verifies whether there is any Mode property of a dynamic link that is unnecessary (i.e., could be safely removed)
    /// The output is written on OptimizationLogFilePath
    /// <example>
    /// For example:
    /// <code>
    /// Verify_7_DynamicLinkModes();
    /// </code>
    /// will attempt to verify dynamic link modes for the project.
    /// If verification fails, it logs an error message.
    /// </example>
    /// </summary>
    /// <remarks>
    /// Ensures that all dynamic link modes are properly handled within the project's logic objects.
    /// </remarks>
    [ExportMethod]
    public void Verify_7_DynamicLinkModes()
    {
        try
        {
            var analyzer = new DynamicLinkModeAnalyzer(LogicObject.Context);
            AnalyzeProject(analyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning(ex.Message);
        }
    }

    /// <summary>
    /// Optimizes the project by removing unnecessary Mode properties of dynamic links
    /// The changelog is written on OptimizationLogFilePath
    /// <example>
    /// For example:
    /// <code>
    /// Optimize_7_DynamicLinkModes();
    /// </code>
    /// will optimize the project's dynamic link modes.
    /// </example>
    /// </summary>
    /// <remarks>
    /// No parameters are required for this method.
    /// </remarks>
    [ExportMethod]
    public void Optimize_7_DynamicLinkModes()
    {
        var analyzer = new DynamicLinkModeAnalyzer(LogicObject.Context);
        AnalyzeProject(analyzer, AnalysisType.Optimize);
    }

    /// <summary>
    /// This method verifies the project by analyzing different types of analyzers.
    /// If a VerificationException occurs during the analysis, it logs an error message.
    /// </summary>
    /// <remarks>
    /// Project verification stops if any exception occurs during the process.
    /// </remarks>
    [ExportMethod]
    public void VerifyProject()
    {
        try
        {
            var dataItemTemplateAnalyzer = new DataItemTemplateAnalyzer(LogicObject.Context);
            AnalyzeProject(dataItemTemplateAnalyzer, AnalysisType.Verify);
            var instanceDeclarationAnalyzer = new InstanceDeclarationAnalyzer(LogicObject.Context);
            AnalyzeProject(instanceDeclarationAnalyzer, AnalysisType.Verify);
            var optionalInstanceDeclarationAnalyzer = new OptionalInstanceDeclarationAnalyzer();
            AnalyzeProject(optionalInstanceDeclarationAnalyzer, AnalysisType.Verify);
            var prototypeAnalyzer = new PrototypeAnalyzer();
            AnalyzeProject(prototypeAnalyzer, AnalysisType.Verify);
            var analyzer = new ModellingRuleAnalyzer(LogicObject.Context);
            AnalyzeProject(analyzer, AnalysisType.Verify);
            var readWriteModeAnalyzer = new ReadWriteModeAnalyzer(LogicObject.Context);
            AnalyzeProject(readWriteModeAnalyzer, AnalysisType.Verify);
            var dynamicLinkModeAnalyzer = new DynamicLinkModeAnalyzer(LogicObject.Context);
            AnalyzeProject(dynamicLinkModeAnalyzer, AnalysisType.Verify);
        }
        catch (VerificationException ex)
        {
            Log.Warning($"Project verification stopped: {ex.Message}");
        }
    }

    /// <summary>
    /// This method optimizes project analysis by calling various analyzers with the Optimization type.
    /// <example>
    /// For example:
    /// <code>
    /// OptimizeProject();
    /// </code>
    /// will call all specified analyzers for optimization.
    /// </example>
    /// </summary>
    /// <remarks>
    /// The method calls multiple analyzers to optimize the project.
    /// Each analyzer is called once with the Optimization type parameter.
    /// </remarks>
    [ExportMethod]
    public void OptimizeProject()
    {
        var dataItemTemplateAnalyzer = new DataItemTemplateAnalyzer(LogicObject.Context);
        AnalyzeProject(dataItemTemplateAnalyzer, AnalysisType.Optimize);
        var instanceDeclarationAnalyzer = new InstanceDeclarationAnalyzer(LogicObject.Context);
        AnalyzeProject(instanceDeclarationAnalyzer, AnalysisType.Optimize);
        var optionalInstanceDeclarationAnalyzer = new OptionalInstanceDeclarationAnalyzer();
        AnalyzeProject(optionalInstanceDeclarationAnalyzer, AnalysisType.Optimize);
        var prototypeAnalyzer = new PrototypeAnalyzer();
        AnalyzeProject(prototypeAnalyzer, AnalysisType.Optimize);
        var modellingRuleAnalyzer = new ModellingRuleAnalyzer(LogicObject.Context);
        AnalyzeProject(modellingRuleAnalyzer, AnalysisType.Optimize);
        var readWriteModeAnalyzer = new ReadWriteModeAnalyzer(LogicObject.Context);
        AnalyzeProject(readWriteModeAnalyzer, AnalysisType.Optimize);
        var dynamicLinkModeAnalyzer = new DynamicLinkModeAnalyzer(LogicObject.Context);
        AnalyzeProject(dynamicLinkModeAnalyzer, AnalysisType.Optimize);
    }

    #region Internal functions

    private enum AnalysisType
    {
        Verify,
        Optimize
    }

    /// <summary>
    /// Converts an <see cref="AnalysisType"/> enum value to its corresponding string representation.
    /// <example>
    /// For instance:
    /// <code>
    /// string typeString = AnalysisTypeToString(AnalysisType.Verify);
    /// </code>
    /// would yield <c>"verification"</c>.
    /// </example>
    /// </summary>
    /// <param name="analysisType">An enumeration value representing the analysis type.</param>
    /// <returns>A string indicating whether it's a verification or optimization task.</returns>
    /// <remarks>
    /// The function uses a switch statement to map each <see cref="AnalysisType"/> value to its respective string description.
    /// If the provided <paramref name="analysisType"/> does not match any known value, it returns an empty string.
    /// </remarks>
    private string AnalysisTypeToString(AnalysisType analysisType)
    {
        switch (analysisType)
        {
            case AnalysisType.Verify:
                return "verification";
            case AnalysisType.Optimize:
                return "optimization";
            default:
                return "";
        }
    }

    [Serializable]
    private class VerificationException : Exception
    {
        /// <summary>
        /// This constructor creates a new instance of the VerificationException class with the specified message.
        /// <example>
        /// For example:
        /// <code>
        /// VerificationException exception = new VerificationException("Invalid data provided.");
        /// </code>
        /// will result in an object of type VerificationException being created with the message "Invalid data provided."
        /// </example>
        /// </summary>
        /// <param name="message">The error message that explains the problem.</param>
        /// <remarks></remarks>
        /// <returns>
        /// The newly created VerificationException instance.
        /// </returns>
        public VerificationException(string message)
                    : base(message)
        { }
    };

    /// <summary>
    /// This method analyzes a project based on specified analysis type.
    /// If optimization log file does not exist, it skips further processing.
    /// It logs the start time of each analysis type and verifies the analysis.
    /// If no optimizations are found, it logs that no optimizations are needed.
    /// If the analysis type is optimize, it performs optimizations.
    /// A report is appended to the report file, and an exception is thrown if verification is required.
    /// Otherwise, it logs the end of the analysis type.
    /// </summary>
    /// <param name="analyzer">The project analyzer instance.</param>
    /// <param name="analysisType">The type of analysis to perform.</param>
    /// <returns>Avoid returning anything from this method as it's part of a larger process.</returns>
    /// <remarks>
    /// For example:
    /// <code>
    /// var analyzer = new ProjectAnalyzer();
    /// AnalyzeProject(analyzer, AnalysisType.Verify);
    /// </code>
    /// will call the method with Verify analysis type.
    /// </remarks>
    private void AnalyzeProject(ProjectAnalyzer analyzer, AnalysisType analysisType)
    {
        if (!CheckOptimizationLogFile())
            return;

        var analysisName = analyzer.AnalysisName();
        Log.Info($"Starting {analysisName} {AnalysisTypeToString(analysisType)}...");

        analyzer.Verify();

        if (!analyzer.HasSomethingToOptimize())
        {
            Log.Info($"No optimizations needed for {analysisName}");
            return;
        }

        if (analysisType == AnalysisType.Optimize)
            analyzer.Optimize();

        var report = analyzer.GetAnalysisReport();
        AppendToReportFile(analysisName, analysisType, report);

        if (analysisType == AnalysisType.Verify)
            throw new VerificationException($"{analysisName} need optimizations");

        Log.Info($"{analysisName} {AnalysisTypeToString(analysisType)} ended.");
    }

    /// <summary>
    /// This method retrieves the optimization log file path from the specified variable and returns it as a URI resource.
    /// If the OptimizationLogFilePath variable is not found, an exception will be thrown.
    /// </summary>
    /// <returns>
    /// A Uri representing the optimized log file path.
    /// </returns>
    private string GetOptimizationLogFilePath()
    {
        var reportFilePathVariable = LogicObject.GetVariable("OptimizationLogFilePath");
        if (reportFilePathVariable == null)
            throw new Exception("OptimizationLogFilePath variable not found");

        return new ResourceUri(reportFilePathVariable.Value).Uri;
    }

    private bool CheckOptimizationLogFile()
    {
        var uri = GetOptimizationLogFilePath();
        if (string.IsNullOrEmpty(uri))
        {
            Log.Warning("OptimizationLogFilePath not specified");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Appends the given report to an existing file containing optimization logs for a specific project and analysis type.
    /// If no path is provided, it logs a warning message and returns without writing anything.
    /// The function writes detailed information about the current date, project details, and analysis to the file,
    /// followed by the provided report text, and finally flushes the stream writer before disposing it.
    /// It also logs a success message indicating that the analysis log has been successfully appended to the file.
    /// </summary>
    /// <param name="analysisName">The name of the analysis.</param>
    /// <param name="analysisType">The type of analysis.</param>
    /// <param name="report">The report content to be added to the log.</param>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// AppendToReportFile("MyAnalysis", AnalysisType.Calculation, "This is the calculation report.");
    /// </code>
    /// Results in logging the current date, project details, and the analysis name along with the provided report into the specified file.
    /// </remarks>
    private void AppendToReportFile(string analysisName, AnalysisType analysisType, string report)
    {
        var uri = GetOptimizationLogFilePath();
        if (string.IsNullOrEmpty(uri))
        {
            Log.Warning("OptimizationLogFilePath not specified");
            return;
        }

        var streamWriter = new StreamWriter(uri, true, Encoding.UTF8);

        var analysisTypeName = AnalysisTypeToString(analysisType);

        streamWriter.WriteLine("--------------------------------------------------------------------------------");
        streamWriter.WriteLine($"{DateTime.Now} - Project: {Project.Current.BrowseName} - {analysisTypeName}: {analysisName}");
        streamWriter.WriteLine("--------------------------------------------------------------------------------");
        streamWriter.WriteLine(report);
        streamWriter.WriteLine("--------------------------------------------------------------------------------\r\n");
        streamWriter.Flush();
        streamWriter.Dispose();
        Log.Info($"Analysis log written to {uri}");
    }

    #endregion
}
