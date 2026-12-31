#if DEBUG
#nullable enable

using System.Collections;
using Terraria;

namespace TheArchitectsBlueprintMod.Core.TestCases
{
    /// <summary>
    /// One discovered outcome. Id is the Case Tag; Description is the Test Scenario;
    /// NodeId is the catalogue key without a partition suffix.
    /// </summary>
    internal interface ITestCase
    {
        /// <summary>Case Tag, with [partition-id] appended when the outcome is parametrized.</summary>
        string Id { get; }

        /// <summary>Test Scenario title.</summary>
        string Description { get; }

        /// <summary>Category. Matches the attribute on the outcome method.</summary>
        TestCaseType Type { get; }

        /// <summary>Catalogue key: subject path, behavior class, and outcome method.</summary>
        string NodeId { get; }

        /// <summary>Repo-relative subject file path.</summary>
        string SubjectPath { get; }

        /// <summary>Behavior class name.</summary>
        string BehaviorName { get; }

        /// <summary>Outcome method name.</summary>
        string OutcomeName { get; }

        /// <summary>Layer folder: core, world, client, or multiplayer.</summary>
        string Layer { get; }

        /// <summary>Feature slug used by /tab.test run and list, e.g. projection or paste-mp.</summary>
        string FeatureSlug { get; }

        /// <summary>Runs the outcome. May yield across frames.</summary>
        IEnumerator Run(Player player, ITestCaseReporter reporter);
    }
}
#endif
