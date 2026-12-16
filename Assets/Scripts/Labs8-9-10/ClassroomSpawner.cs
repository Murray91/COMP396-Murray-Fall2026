using System.Text;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class ClassroomSpawner : SimulationBehaviour,
    IPlayerJoined
{
    [Header("Player Settings")]
    [SerializeField] private GameObject playerPrefab;

    [SerializeField]
    private Vector3 spawnPosition =
        new Vector3(0f, 0.1f, 0f);

    [SerializeField] private float spawnSpacing = 3f;

    [Tooltip("Optional marker in the playable area. If not assigned, use Spawn Position.")]
    [SerializeField] private Transform spawnPoint;

    [Header("Debug")]
    [SerializeField] private bool showRoomDiagnostics = true;

    [Header("Network Settings")]
    [SerializeField]
    private string sessionName =
        "COMP396-Lab8-9-10-Test4";

    [SerializeField] private int maxPlayers = 4;

    private static ClassroomSpawner activeSpawner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeSpawner = null;
    }

    private NetworkRunner networkRunner;
    private NetworkObject localPlayerObject;

    private bool isSpawning;
    private bool sessionReady;

    private async void Start()
    {
        // Never allow a player prefab to start networking.
        if (GetComponentInParent<NetworkObject>(true) != null)
        {
            Debug.LogError(
                "Remove ClassroomSpawner from the player prefab!",
                this
            );

            enabled = false;
            return;
        }

        networkRunner = GetComponent<NetworkRunner>();

        if (networkRunner == null)
        {
            Debug.LogError(
                "ClassroomSpawner must be on NetworkRunner.",
                this
            );

            return;
        }

        // Prevent duplicate startup.
        if (activeSpawner != null &&
            activeSpawner != this)
        {
            Debug.LogWarning(
                "Duplicate ClassroomSpawner blocked.",
                this
            );

            enabled = false;
            return;
        }

        activeSpawner = this;

        if (playerPrefab == null ||
            playerPrefab.GetComponent<NetworkObject>() == null)
        {
            Debug.LogError(
                "Assign a valid networked Player Prefab!",
                this
            );

            return;
        }

        // Avoid starting a runner twice.
        if (networkRunner.IsRunning)
        {
            Debug.LogError(
                "Another script has already started the runner. " +
                "Disable BasicSpawner and duplicate start scripts."
            );

            return;
        }

        NetworkSceneManagerDefault sceneManager =
            GetComponent<NetworkSceneManagerDefault>();

        if (sceneManager == null)
        {
            sceneManager = gameObject
                .AddComponent<NetworkSceneManagerDefault>();
        }

        int sceneIndex =
            gameObject.scene.buildIndex;

        if (sceneIndex < 0)
        {
            Debug.LogError(
                "Add PhotonStart to Build Profiles!"
            );

            return;
        }

        NetworkSceneInfo sceneInfo =
            new NetworkSceneInfo();

        sceneInfo.AddSceneRef(
            SceneRef.FromIndex(sceneIndex),
            LoadSceneMode.Single
        );

        try
        {
            var result = await networkRunner.StartGame(
                new StartGameArgs
                {
                    GameMode = GameMode.Shared,
                    SessionName = sessionName,
                    PlayerCount = Mathf.Max(2, maxPlayers),
                    Scene = sceneInfo,
                    SceneManager = sceneManager
                }
            );

            if (!result.Ok)
            {
                Debug.LogError(
                    "Connection failed: " +
                    result.ShutdownReason
                );

                return;
            }

            if (this == null || networkRunner == null)
                return;

            sessionReady = true;

            Debug.Log(
                "Connected to room: " +
                networkRunner.SessionInfo.Name +
                " | Region: " +
                networkRunner.SessionInfo.Region +
                " | Players: " +
                networkRunner.SessionInfo.PlayerCount
            );

            SpawnLocalPlayer(networkRunner.LocalPlayer);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    public void PlayerJoined(PlayerRef player)
    {
        Debug.Log("Player joined: " + player);

        SpawnLocalPlayer(player);
    }

    private async void SpawnLocalPlayer(PlayerRef player)
    {
        if (!sessionReady ||
            !isActiveAndEnabled ||
            networkRunner == null ||
            !networkRunner.IsRunning ||
            isSpawning ||
            localPlayerObject != null)
        {
            return;
        }

        if (player == PlayerRef.None ||
            player != networkRunner.LocalPlayer)
        {
            return;
        }

        if (networkRunner.TryGetPlayerObject(
            player, out NetworkObject existing))
        {
            if (existing != null)
            {
                localPlayerObject = existing;
                return;
            }
        }

        isSpawning = true;

        try
        {
            Vector3 basePosition = spawnPoint != null
                ? spawnPoint.position : spawnPosition;
            Vector3 offsetDirection = spawnPoint != null
                ? spawnPoint.right : Vector3.right;

            Vector3 position = basePosition + offsetDirection *
                Mathf.Max(0, player.AsIndex - 1) * Mathf.Max(0.5f, spawnSpacing);

            NetworkObject prefabObject =
                playerPrefab.GetComponent<NetworkObject>();

            // Async spawning prevents synchronous
            // prefab loading exceptions.
            localPlayerObject =
                await networkRunner.SpawnAsync(
                    prefabObject,
                    position,
                    spawnPoint != null ? spawnPoint.rotation : Quaternion.identity
                );

            if (localPlayerObject != null &&
                networkRunner != null &&
                networkRunner.IsRunning)
            {
                networkRunner.SetPlayerObject(
                    player,
                    localPlayerObject
                );

                Debug.Log(
                    "Successfully spawned player: " + player +
                    " at " + position + " | StateAuthority: " +
                    localPlayerObject.StateAuthority);
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            isSpawning = false;
        }
    }

    private void OnGUI()
    {
        if (!showRoomDiagnostics)
            return;

        if (networkRunner == null || !networkRunner.IsRunning ||
            !networkRunner.SessionInfo.IsValid)
        {
            GUI.Box(new Rect(12, 12, 410, 34), "Photon: connecting...");
            return;
        }

        StringBuilder report = new StringBuilder();
        report.AppendLine("PHOTON SHARED | " + networkRunner.SessionInfo.Name);
        report.AppendLine("Region: " + networkRunner.SessionInfo.Region +
            "   Players: " + networkRunner.SessionInfo.PlayerCount + "/" +
            networkRunner.SessionInfo.MaxPlayers +
            "   Local: " + networkRunner.LocalPlayer);

        int lines = 2;
        foreach (PlayerRef player in networkRunner.ActivePlayers)
        {
            report.Append(player == networkRunner.LocalPlayer ? "YOU " : "REMOTE ");
            report.Append(player + "  ");
            if (networkRunner.TryGetPlayerObject(player, out NetworkObject obj) &&
                obj != null)
            {
                report.Append(obj.HasStateAuthority ? "OWNER " : "PROXY ");
                report.Append(obj.transform.position.ToString("F1"));
            }
            else
            {
                report.Append("waiting for avatar");
            }
            report.AppendLine();
            lines++;
        }

        GUI.Box(new Rect(12, 12, 410, 24 + lines * 18), report.ToString());
    }

    private void OnDestroy()
    {
        if (activeSpawner == this)
            activeSpawner = null;
    }
}