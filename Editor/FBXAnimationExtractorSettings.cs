using UnityEngine;
using UnityEditor;
using System;
using System.Collections.Generic;

/// <summary>
/// FBX Animation Extractorの設定を保存するScriptableObject
/// </summary>
[CreateAssetMenu(fileName = "FBXAnimationExtractorSettings", menuName = "Tools/FBX Animation Extractor Settings")]
public class FBXAnimationExtractorSettings : ScriptableObject
{
    [Tooltip("処理対象のFBXが含まれるフォルダ")]
    public DefaultAsset targetDirectory;

    [Tooltip("CopyFromOther設定で使用するアバター")]
    public Avatar sourceAvatar;

    [Tooltip("アニメーションファイルの保存先フォルダ")]
    public DefaultAsset outputDirectory;

    [Tooltip("後処理ルールのリスト")]
    public List<AnimationPostProcessRule> postProcessRules = new List<AnimationPostProcessRule>();
}

/// <summary>
/// アニメーション後処理ルール
/// </summary>
[Serializable]
public class AnimationPostProcessRule
{
    [Tooltip("対象となるアニメーション名（部分一致）")]
    public string targetName;

    [Tooltip("削除するフレームのリスト（0始まり）")]
    public List<int> framesToDelete = new List<int>();

    [Tooltip("0Fにキーがない場合、最初のキーを0Fに移動し、後続のキーもオフセットする")]
    public bool shiftToZeroFrame = true;
}
