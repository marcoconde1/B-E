using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class AnimatorCleaner
{
    [MenuItem("Tools/Limpiar TODOS los Animator Controllers")]
    public static void CleanAllControllers()
    {
        CloseAnimatorWindowIfOpen();

        string[] guids = AssetDatabase.FindAssets("t:AnimatorController");
        int totalRemoved = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) continue;

            int removedInController = 0;
            HashSet<UnityEngine.Object> validObjects = new HashSet<UnityEngine.Object>();
            validObjects.Add(controller);

            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                if (layer.stateMachine != null)
                {
                    removedInController += CleanStateMachine(layer.stateMachine, validObjects);
                }
            }

            UnityEngine.Object[] allSubAssets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (UnityEngine.Object subAsset in allSubAssets)
            {
                if (subAsset == null) continue;
                if (subAsset is AnimatorStateTransition && !validObjects.Contains(subAsset))
                {
                    UnityEngine.Object.DestroyImmediate(subAsset, true);
                    removedInController++;
                }
            }

            if (removedInController > 0)
            {
                EditorUtility.SetDirty(controller);
                totalRemoved += removedInController;
                Debug.Log("Reparado: " + path + " (elementos eliminados: " + removedInController + ")");
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Limpieza completada. Total eliminado: " + totalRemoved);
    }

    private static void CloseAnimatorWindowIfOpen()
    {
        Type animatorWindowType = typeof(EditorWindow).Assembly.GetType("UnityEditor.Graphs.AnimatorControllerTool");
        if (animatorWindowType != null)
        {
            UnityEngine.Object[] windows = Resources.FindObjectsOfTypeAll(animatorWindowType);
            foreach (UnityEngine.Object win in windows)
            {
                if (win is EditorWindow editorWin)
                {
                    editorWin.Close();
                }
            }
        }
    }

    private static int CleanStateMachine(AnimatorStateMachine sm, HashSet<UnityEngine.Object> validObjects)
    {
        int count = 0;
        validObjects.Add(sm);

        List<AnimatorStateTransition> validAny = new List<AnimatorStateTransition>();
        foreach (AnimatorStateTransition t in sm.anyStateTransitions)
        {
            if (IsValidTransition(t))
            {
                validAny.Add(t);
                validObjects.Add(t);
            }
            else count++;
        }
        sm.anyStateTransitions = validAny.ToArray();

        List<AnimatorTransition> validEntry = new List<AnimatorTransition>();
        foreach (AnimatorTransition t in sm.entryTransitions)
        {
            if (t != null && (t.isExit || t.destinationState != null || t.destinationStateMachine != null))
            {
                validEntry.Add(t);
                validObjects.Add(t);
            }
            else count++;
        }
        sm.entryTransitions = validEntry.ToArray();

        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state == null) continue;
            validObjects.Add(child.state);

            List<AnimatorStateTransition> validStateTrans = new List<AnimatorStateTransition>();
            foreach (AnimatorStateTransition t in child.state.transitions)
            {
                if (IsValidTransition(t))
                {
                    validStateTrans.Add(t);
                    validObjects.Add(t);
                }
                else count++;
            }
            child.state.transitions = validStateTrans.ToArray();
        }

        foreach (ChildAnimatorStateMachine subSm in sm.stateMachines)
        {
            if (subSm.stateMachine == null) continue;

            AnimatorTransition[] smTransitions = sm.GetStateMachineTransitions(subSm.stateMachine);
            List<AnimatorTransition> validSmTrans = new List<AnimatorTransition>();
            foreach (AnimatorTransition t in smTransitions)
            {
                if (t != null && (t.isExit || t.destinationState != null || t.destinationStateMachine != null))
                {
                    validSmTrans.Add(t);
                    validObjects.Add(t);
                }
                else count++;
            }
            sm.SetStateMachineTransitions(subSm.stateMachine, validSmTrans.ToArray());

            count += CleanStateMachine(subSm.stateMachine, validObjects);
        }

        return count;
    }

    private static bool IsValidTransition(AnimatorStateTransition t)
    {
        if (t == null) return false;
        return t.isExit || t.destinationState != null || t.destinationStateMachine != null;
    }
}