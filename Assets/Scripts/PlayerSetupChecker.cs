using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Drop this file anywhere in Assets. Nothing to attach: it runs by itself when a scene starts and
/// prints red errors in the Console if the two players are wired together by mistake
/// (a very common problem after duplicating a player object).
///
/// It checks, for every object that has SceneTestMovement:
///   - every script on that player uses the same Player ID (1 or 2), and no two players share one
///   - the Animator, attack point, ground check and ledge check belong to THIS player, not the other one
///   - the old hard-coded PlayerMovement script isn't also attached
/// </summary>
public static class PlayerSetupChecker
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Run()
    {
        SceneTestMovement[] players = Object.FindObjectsByType<SceneTestMovement>(FindObjectsSortMode.None);
        Dictionary<int, string> idOwners = new Dictionary<int, string>();
        int problems = 0;

        foreach (SceneTestMovement movement in players)
        {
            GameObject root = movement.gameObject;
            string who = $"'{root.name}'";

            int id = ReadField(movement, "playerID", -1);

            if (id != 1 && id != 2)
            {
                Error($"{who}: SceneTestMovement has Player ID {id}. It must be 1 or 2.", movement);
                problems++;
            }

            if (idOwners.TryGetValue(id, out string otherName))
            {
                Error($"{who} and '{otherName}' both have Player ID {id}, so they read the same keys. " +
                      "One of them must be 2.", movement);
                problems++;
            }
            else
            {
                idOwners[id] = root.name;
            }

            // Every script on this player must agree on the ID.
            problems += CheckId(root, id, root.GetComponent<PlayerDamage>(), "PlayerDamage");
            problems += CheckId(root, id, root.GetComponent<PlayerAttackAnimation>(), "PlayerAttackAnimation");
            problems += CheckId(root, id, root.GetComponent<MoveAnimation>(), "MoveAnimation");

            // Things this player points at must be part of this player.
            problems += CheckOwn(root, movement, "groundCheck");
            problems += CheckOwn(root, movement, "ledgeCheck");
            problems += CheckOwn(root, root.GetComponent<PlayerDamage>(), "attackPoint");
            problems += CheckOwn(root, root.GetComponent<PlayerAttackAnimation>(), "animator");
            problems += CheckOwn(root, root.GetComponent<MoveAnimation>(), "animator");

            // Old test script: moves the transform with WASD for whoever it's on, ignoring locks and player IDs.
            if (root.GetComponent("PlayerMovement") != null)
            {
                Error($"{who} still has the old PlayerMovement script. It moves the player with WASD directly " +
                      "(ignoring attack locks and Player ID) and fights SceneTestMovement. Remove it.", root);
                problems++;
            }
        }

        if (players.Length == 0)
            return;

        if (problems == 0)
            Debug.Log($"[Setup check] {players.Length} player(s) checked, no cross-wiring found.");
        else
            Debug.LogError($"[Setup check] {problems} problem(s) found above. Fix those first.");
    }

    private static int CheckId(GameObject root, int expectedId, Component script, string scriptName)
    {
        if (script == null)
            return 0;

        int id = ReadField(script, "playerID", -1);

        if (id == expectedId)
            return 0;

        Error($"'{root.name}': {scriptName} has Player ID {id} but SceneTestMovement has {expectedId}. " +
              "This script is reading the wrong player's keys.", script);
        return 1;
    }

    private static int CheckOwn(GameObject root, Component script, string fieldName)
    {
        if (script == null)
            return 0;

        Object value = ReadField<Object>(script, fieldName, null);

        if (value == null)
            return 0;

        Transform t = value is Component c ? c.transform
                    : value is GameObject g ? g.transform
                    : null;

        if (t == null || t.IsChildOf(root.transform))
            return 0;

        Error($"'{root.name}': {script.GetType().Name}.{fieldName} points at '{value.name}' " +
              $"(on '{t.root.name}'), which is NOT part of this player. Drag this player's own one in.", script);
        return 1;
    }

    private static T ReadField<T>(Object target, string fieldName, T fallback)
    {
        if (target == null)
            return fallback;

        FieldInfo field = target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        if (field == null)
            return fallback;

        object value = field.GetValue(target);
        return value is T typed ? typed : fallback;
    }

    private static void Error(string message, Object context)
    {
        Debug.LogError("[Setup check] " + message, context);
    }
}
