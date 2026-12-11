using System;
using UnityEditor;
using UnityEngine;

namespace FourShadows.EditorTools
{
    // Runs a batch-mode entry point and always ends the Unity process with a clear exit code:
    // 0 when the step finished, 1 when it threw. Without this, a failed step can leave a batch run
    // open until someone kills it, and the calling script cannot tell success from failure.
    public static class Batch
    {
        public static void Run(string name, Action step)
        {
            try
            {
                step();
                Debug.Log("[" + name + "] finished.");
            }
            catch (Exception e)
            {
                Debug.LogError("[" + name + "] failed: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }

            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
