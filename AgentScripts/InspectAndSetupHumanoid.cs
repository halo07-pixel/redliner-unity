using System.Linq;
using UnityEditor;
using UnityEngine;

public static class InspectAndSetupHumanoid
{
    public static string Run()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        const string path = "Assets/_Project/Art/Characters/player_humanoid.fbx";
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
            return "ERROR: ModelImporter not found for " + path;

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.SaveAndReimport();

        var assets = AssetDatabase.LoadAllAssetsAtPath(path);
        var avatar = assets.OfType<Avatar>().FirstOrDefault();
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (avatar == null || go == null)
            return "ERROR: Avatar or GameObject missing";

        var lHand = go.transform.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "LeftHand");
        var rHand = go.transform.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "RightHand");
        var head = go.transform.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
        var visor = go.transform.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "VisorMesh");

        string sockets = string.Join(", ",
            new[] { "Socket_Head", "Socket_Back", "Socket_HandLeft", "Socket_HandRight", "Socket_HipLeft", "Socket_HipRight" }
            .Select(s => s + ":" + (go.transform.GetComponentsInChildren<Transform>().Any(t => t.name == s) ? "OK" : "MISSING")));

        return $"Avatar valid={avatar.isValid}, human={avatar.isHuman} | " +
               $"LHand.x={(lHand ? lHand.position.x : 0):F2}, RHand.x={(rHand ? rHand.position.x : 0):F2}, Head.y={(head ? head.position.y : 0):F2} | " +
               $"Sockets: {sockets}";
    }
}
