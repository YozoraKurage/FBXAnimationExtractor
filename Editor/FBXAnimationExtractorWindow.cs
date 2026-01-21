using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// FBXファイルをHumanoidとしてインポートし、アニメーションクリップを抽出するエディタ拡張
/// </summary>
public class FBXAnimationExtractorWindow : EditorWindow
{
    private FBXAnimationExtractorSettings settings;
    private SerializedObject serializedSettings;
    private SerializedProperty targetDirectoryProp;
    private SerializedProperty sourceAvatarProp;
    private SerializedProperty outputDirectoryProp;
    private SerializedProperty postProcessRulesProp;

    private Vector2 scrollPosition;
    private bool showPostProcessRules = true;

    private const string SettingsPath = "Assets/Editor/FBXAnimationExtractorSettings.asset";

    [MenuItem("Tools/FBX Animation Extractor")]
    public static void ShowWindow()
    {
        GetWindow<FBXAnimationExtractorWindow>("FBX Animation Extractor");
    }

    private void OnEnable()
    {
        LoadOrCreateSettings();
    }

    private void LoadOrCreateSettings()
    {
        settings = AssetDatabase.LoadAssetAtPath<FBXAnimationExtractorSettings>(SettingsPath);

        if (settings == null)
        {
            // Editorフォルダが存在しない場合は作成
            string editorFolder = Path.GetDirectoryName(SettingsPath);
            if (!AssetDatabase.IsValidFolder(editorFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Editor");
            }

            settings = CreateInstance<FBXAnimationExtractorSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
        }

        serializedSettings = new SerializedObject(settings);
        targetDirectoryProp = serializedSettings.FindProperty("targetDirectory");
        sourceAvatarProp = serializedSettings.FindProperty("sourceAvatar");
        outputDirectoryProp = serializedSettings.FindProperty("outputDirectory");
        postProcessRulesProp = serializedSettings.FindProperty("postProcessRules");
    }

    private void OnGUI()
    {
        if (serializedSettings == null)
        {
            LoadOrCreateSettings();
        }

        serializedSettings.Update();

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        EditorGUILayout.LabelField("FBX Animation Extractor", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        EditorGUILayout.PropertyField(targetDirectoryProp, new GUIContent("Target Directory", "処理対象のFBXが含まれるフォルダ"));
        EditorGUILayout.PropertyField(sourceAvatarProp, new GUIContent("Source Avatar", "CopyFromOther設定で使用するアバター"));
        EditorGUILayout.PropertyField(outputDirectoryProp, new GUIContent("Output Directory", "アニメーションファイルの保存先フォルダ"));

        EditorGUILayout.Space();

        // 後処理ルールセクション
        showPostProcessRules = EditorGUILayout.Foldout(showPostProcessRules, "Post Process Rules", true);
        if (showPostProcessRules)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(postProcessRulesProp, new GUIContent("Rules"), true);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space();

        // バリデーション
        bool isValid = true;
        if (targetDirectoryProp.objectReferenceValue == null)
        {
            EditorGUILayout.HelpBox("Target Directoryを設定してください。", MessageType.Warning);
            isValid = false;
        }
        if (sourceAvatarProp.objectReferenceValue == null)
        {
            EditorGUILayout.HelpBox("Source Avatarを設定してください。", MessageType.Warning);
            isValid = false;
        }
        if (outputDirectoryProp.objectReferenceValue == null)
        {
            EditorGUILayout.HelpBox("Output Directoryを設定してください。", MessageType.Warning);
            isValid = false;
        }

        EditorGUI.BeginDisabledGroup(!isValid);
        if (GUILayout.Button("Execute", GUILayout.Height(30)))
        {
            serializedSettings.ApplyModifiedProperties();
            ProcessFBXFiles();
        }
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.EndScrollView();

        serializedSettings.ApplyModifiedProperties();
    }

    private void ProcessFBXFiles()
    {
        string targetPath = AssetDatabase.GetAssetPath(settings.targetDirectory);
        string outputPath = AssetDatabase.GetAssetPath(settings.outputDirectory);
        Avatar sourceAvatar = settings.sourceAvatar;

        // FBXファイルを取得
        string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { targetPath });
        string[] fbxPaths = fbxGuids
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.ToLower().EndsWith(".fbx"))
            .ToArray();

        if (fbxPaths.Length == 0)
        {
            Debug.LogWarning("[FBX Animation Extractor] 指定したフォルダにFBXファイルが見つかりませんでした。");
            return;
        }

        Debug.Log($"[FBX Animation Extractor] 処理開始: {fbxPaths.Length}個のFBXファイル");
        try
        {
            for (int i = 0; i < fbxPaths.Length; i++)
            {
                string fbxPath = fbxPaths[i];
                string fbxName = Path.GetFileNameWithoutExtension(fbxPath);

                EditorUtility.DisplayProgressBar("FBX Animation Extractor",
                    $"Processing: {fbxName} ({i + 1}/{fbxPaths.Length})",
                    (float)i / fbxPaths.Length);

                // FBXのインポート設定を変更
                ConfigureModelImporter(fbxPath, sourceAvatar);

                // アニメーションクリップを抽出・保存
                ExtractAndSaveAnimationClip(fbxPath, outputPath, fbxName);

                Debug.Log($"[FBX Animation Extractor] 処理完了: {fbxName}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[FBX Animation Extractor] 全処理完了: {fbxPaths.Length}個のFBXファイルを処理しました。");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private void ConfigureModelImporter(string fbxPath, Avatar sourceAvatar)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[FBX Animation Extractor] Failed to get ModelImporter for: {fbxPath}");
            return;
        }

        // Humanoidとして設定
        importer.animationType = ModelImporterAnimationType.Human;

        // Avatar設定
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = sourceAvatar;

        // クリップのアニメーション設定を更新
        ModelImporterClipAnimation[] clipAnimations = importer.clipAnimations;

        // clipAnimationsが空の場合はdefaultClipAnimationsを使用
        if (clipAnimations == null || clipAnimations.Length == 0)
        {
            clipAnimations = importer.defaultClipAnimations;
        }

        for (int i = 0; i < clipAnimations.Length; i++)
        {
            ModelImporterClipAnimation clip = clipAnimations[i];

            // Root Transform Rotation
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;

            // Root Transform Position (Y)
            clip.lockRootHeightY = true;
            clip.keepOriginalPositionY = true;

            // Root Transform Position (XZ)
            clip.lockRootPositionXZ = true;
            clip.keepOriginalPositionXZ = true;

            clipAnimations[i] = clip;
        }

        importer.clipAnimations = clipAnimations;

        // 設定を保存して再インポート
        importer.SaveAndReimport();
    }

    private void ExtractAndSaveAnimationClip(string fbxPath, string outputPath, string fbxName)
    {
        // FBXからアニメーションクリップを取得
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        AnimationClip sourceClip = assets
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        if (sourceClip == null)
        {
            Debug.LogWarning($"[FBX Animation Extractor] No animation clip found in: {fbxPath}");
            return;
        }

        string outputFilePath = $"{outputPath}/{fbxName}.anim";
        AnimationClip existingClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(outputFilePath);

        AnimationClip targetClip;

        if (existingClip != null)
        {
            // 既存ファイルがある場合: メタデータを保存してから中身を置き換え
            AnimationClipSettings existingSettings = AnimationUtility.GetAnimationClipSettings(existingClip);

            // カーブデータをコピー（既存のクリップをクリアしてからコピー）
            existingClip.ClearCurves();
            
            // EditorCurveBindingを使用してカーブをコピー
            EditorCurveBinding[] curveBindings = AnimationUtility.GetCurveBindings(sourceClip);
            foreach (var binding in curveBindings)
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(sourceClip, binding);
                AnimationUtility.SetEditorCurve(existingClip, binding, curve);
            }

            // ObjectReferenceカーブもコピー
            EditorCurveBinding[] objectBindings = AnimationUtility.GetObjectReferenceCurveBindings(sourceClip);
            foreach (var binding in objectBindings)
            {
                ObjectReferenceKeyframe[] keyframes = AnimationUtility.GetObjectReferenceCurve(sourceClip, binding);
                AnimationUtility.SetObjectReferenceCurve(existingClip, binding, keyframes);
            }

            // 既存のメタデータ設定を復元
            AnimationUtility.SetAnimationClipSettings(existingClip, existingSettings);

            targetClip = existingClip;
            EditorUtility.SetDirty(existingClip);
        }
        else
        {
            // 新規ファイルの場合: 新しいAnimationClipを作成
            AnimationClip newClip = new AnimationClip();
            EditorUtility.CopySerialized(sourceClip, newClip);
            newClip.name = fbxName;
            AssetDatabase.CreateAsset(newClip, outputFilePath);
            targetClip = newClip;
        }

        // 後処理を適用
        ApplyPostProcessRules(targetClip, fbxName);
    }

    private void ApplyPostProcessRules(AnimationClip clip, string clipName)
    {
        if (settings.postProcessRules == null || settings.postProcessRules.Count == 0)
            return;

        // マッチするルールを探す
        AnimationPostProcessRule matchingRule = null;
        foreach (var rule in settings.postProcessRules)
        {
            if (!string.IsNullOrEmpty(rule.targetName) && clipName.Contains(rule.targetName))
            {
                matchingRule = rule;
                break;
            }
        }

        if (matchingRule == null)
            return;

        Debug.Log($"[FBX Animation Extractor] 後処理ルールを適用: {matchingRule.targetName} -> {clipName}");

        // フレームレートを取得
        float frameRate = clip.frameRate;
        if (frameRate <= 0) frameRate = 30f;

        // カーブを取得
        EditorCurveBinding[] curveBindings = AnimationUtility.GetCurveBindings(clip);

        foreach (var binding in curveBindings)
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            if (curve == null || curve.keys.Length == 0)
                continue;

            // 1. 指定フレームを削除
            if (matchingRule.framesToDelete != null && matchingRule.framesToDelete.Count > 0)
            {
                curve = DeleteFrames(curve, matchingRule.framesToDelete, frameRate);
            }

            // 2. 0Fへのシフト処理
            if (matchingRule.shiftToZeroFrame)
            {
                curve = ShiftToZeroFrame(curve);
            }

            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        EditorUtility.SetDirty(clip);
    }

    private AnimationCurve DeleteFrames(AnimationCurve curve, List<int> framesToDelete, float frameRate)
    {
        // 削除対象のフレームを時間に変換
        HashSet<float> timesToDelete = new HashSet<float>();
        foreach (int frame in framesToDelete)
        {
            float time = frame / frameRate;
            timesToDelete.Add(time);
        }

        // 削除対象でないキーのみを保持
        List<Keyframe> newKeys = new List<Keyframe>();
        float tolerance = 0.0001f;

        foreach (var key in curve.keys)
        {
            bool shouldDelete = false;
            foreach (float deleteTime in timesToDelete)
            {
                if (Mathf.Abs(key.time - deleteTime) < tolerance)
                {
                    shouldDelete = true;
                    break;
                }
            }

            if (!shouldDelete)
            {
                newKeys.Add(key);
            }
        }

        AnimationCurve newCurve = new AnimationCurve(newKeys.ToArray());
        return newCurve;
    }

    private AnimationCurve ShiftToZeroFrame(AnimationCurve curve)
    {
        if (curve.keys.Length == 0)
            return curve;

        // 最初のキーの時間を取得
        float firstKeyTime = curve.keys[0].time;

        // すでに0Fから始まっている場合は何もしない
        if (Mathf.Approximately(firstKeyTime, 0f))
            return curve;

        // 全てのキーをオフセット
        Keyframe[] keys = curve.keys;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].time -= firstKeyTime;
        }

        return new AnimationCurve(keys);
    }
}
