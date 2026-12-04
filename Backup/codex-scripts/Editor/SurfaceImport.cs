using UnityEditor;
namespace BlackGate {
public sealed class SurfaceImport : AssetPostprocessor {
    void OnPreprocessTexture(){
        if(!assetPath.Contains("/Resources/Surface/"))return;
        var t=(TextureImporter)assetImporter;t.sRGBTexture=!System.IO.Path.GetFileNameWithoutExtension(assetPath).EndsWith("_n");
        t.maxTextureSize=1024;t.mipmapEnabled=true;t.anisoLevel=4;
    }
    void OnPreprocessModel(){
        if(!assetPath.Contains("/Resources/Evidence/"))return;
        var m=(ModelImporter)assetImporter;m.importAnimation=false;m.optimizeGameObjects=false;
        m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;m.materialLocation=ModelImporterMaterialLocation.InPrefab;m.importBlendShapes=false;
    }
}
}