#region Using directives

using System;
using System.Text.RegularExpressions;
using FTOptix.HMIProject;
using FTOptix.NetLogic;
using UAManagedCore;

#endregion

public class FixAliasDynamicLinkMode : BaseNetLogic
{
    /*
     * This code is used to fix an anomaly that was introduced in FT Optix 1.3.X
     * and resolved in 1.3.0.875. The issue was that the dynamic link used in 
     * Aliases were generated with a Mode node that should not be there. This
     * script will recursively search for all Mode nodes under Aliases and delete
     * the broken elements.
     * 
     * Run this script if the Runtime Output shows the following error:
     *      Unsupported attribute id '1'
     * 
     * Refers to: SWCVISTA-16414
     * 
     */
    
    /// <summary>
    /// This method initiates a long-running task to search for nodes using the SearchForNodes logic object.
    /// </summary>
    /// <remarks>
    /// The Start() method will begin executing the task asynchronously.
    /// </remarks>
    /// <param name="checkLinks">
    /// A LongRunningTask instance that represents the ongoing search process.
    /// </param>
    [ExportMethod]
    public void FixBrokenLinks()
    {
        // Execute the code asynchronously to prevent the UI from freezing
        var checkLinks = new LongRunningTask(SearchForNodes, LogicObject);
        checkLinks.Start();
    }

    /// <summary>
    /// Recursively searches for nodes within the project's children.
    /// If a node has child nodes, it recursively calls itself on those child nodes.
    /// Logs information about parsed elements and fixed links during execution.
    /// </summary>
    /// <remarks>
    /// Searches through each child node in the current project until all sub-nodes are processed.
    /// </remarks>
    /// <param name="node">The node to start the search from.</param>
    /// <returns>No return value.</returns>
    private void SearchForNodes()
    {
        // Start recursive search in the current project
        foreach (var node in Project.Current.Children)
        {
            if (node.Children.Count > 0)
                RecursiveSearch(node);
        }
        // Log results
        Log.Info("FixAliasDynamicLinkMode", $"Parsed {parsedElements} project elements, fixed {deletedElements} malformed links");
    }

    /// <summary>
    /// Recursively searches for nodes within the given starting node.
    /// If a node has child nodes, it recursively calls itself on those child nodes.
    /// Logs information about parsed elements and fixed links during execution.
    /// </summary>
    private void RecursiveSearch(IUANode startingNode)
    {
        foreach (var child in startingNode.Children)
        {
            if (child.Children.Count > 0)
                // Recursive call to search for children
                RecursiveSearch(child);
            else
            {
                ++parsedElements;
                if (child.BrowseName == "Mode")
                {
                    // Make sure we are in the right path and not in a custom variable
                    var regexString = @"InputArguments/AliasNode/DynamicLink_\d+/Mode";
                    var nodePath = Log.Node(child);
                    if (Regex.IsMatch(nodePath, regexString))
                    {
                        // We can either set the Mode as ReadOnly or delete it to revert to default
                        Log.Debug("FixAliasDynamicLinkMode", $"Removing malformed node at \"{nodePath}\"");
                        child.Delete();
                        ++deletedElements;
                    }
                }
            }
        }
    }

    long parsedElements = 0;
    long deletedElements = 0;
}
