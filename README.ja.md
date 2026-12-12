# Unilil

> [!IMPORTANT]
> 本リポジトリは製作途中で、まだ未完成です。
> 利用の際は自己責任でお願いします。

[English](README.md)

Unityで、lilToonマテリアルに関連するアバターギミックをliltoon関連マテリアルにおいても使用できるようにするためのツールです。

## 概要

- **Unityバージョン：** 6000.0.67f1
- **必要環境：** lilToon
- **メニュー：** `nur_ieren > Unilil`
- **対応機能：**
  - NDMFのビルドパスに組み込むギミックの展開
  - シーン上のアバターに対するAnimator Controller / Animation Clipの変換

## 機能

### NDMF連携

- lilToon本体のギミックAnimation Clipを、アバター内のlilToon派生シェーダーを使うRendererにも反映します。
- 変更対象はビルド用に複製されたクリップだけで、元のマテリアルやアセットは変更しません。
- EyeContactFXとUzumoreShaderを併用する場合は、ビルド時にUzumoreShaderのマテリアルをEyeContactFXから扱える形へ載せ替えます。
- `Unilil Widen lilToon Targets` コンポーネントで、レポートのみの実行、派生シェーダー以外の対象、除外Rendererやプロパティなどを設定できます。

### 手動変換

- シーン上のアバターからAnimator ControllerとAnimation Clipを収集し、lilToon系マテリアルへ必要なプロパティへの変更を解析します。
- ドライランでは、変更内容をファイルには書き込まずにConsoleへレポートを表示します。
- 変換を実行すると、元のControllerやClipを直接変更せず、アバターに割り当てるための複製を生成します。
- プロパティ名の置換や、補間できないToggle・Int相当のバインディングを段階切り替えへ変換できます。

## 導入

1. このリポジトリのファイルをUnityプロジェクト内の `Assets/nur_ieren/Unilil` に配置してください。
2. lilToonをプロジェクトに導入します。
3. NDMF 1.7.2以降を導入してください。NDMFは必須で、無いとコンパイルできません。1.7.2未満ではVRChat SDKが `Unilil Widen lilToon Targets` の削除警告を出す場合があります。その警告にSDKのAuto Fixを使うと設定コンポーネントが消えてUnililが無効になるため、使わないでください。

## 使い方

### ビルド時にギミックを拡張する

1. Hierarchyでアバターのルートを選択します。
2. `nur_ieren > Unilil > Add Unilil to Selected Avatar` を選び、設定コンポーネントをアバターへ追加します。設定コンポーネント入りのPrefabだけを `nur_ieren > Unilil > Create Unilil Prefab` から生成することもできます。
3. 必要に応じて、コンポーネントの設定を調整します。
4. アバターをビルドすると、lilToon本体を拡張元として派生シェーダーへアニメーションバインディングがコピーされます。

### シーン上のアバターを手動で変換する

1. Hierarchyでシーン上のアバターのルートを選択します。
2. `nur_ieren > Unilil > Dry Run (Analyze Avatar)` を選び、まず変更内容を確認します。
3. 問題がなければ `nur_ieren > Unilil > Convert Avatar Gimmicks` を選びます。
4. 変換対象のControllerとClipの複製を生成し、アバターの参照を生成物へ切り替えます。

生成物は `Assets/nur_ieren/Unilil/Generated/<アバター名>/` に保存されます。生成先は `nur_ieren > Unilil > Open Generated Folder` から開けます。

## 設定項目

### Unilil Widen lilToon Targets

- **Support Tools** — lilToon専用ツールの設定と派生マテリアルをビルド時に連携します。（既定：ON）
- **Report Only** — ONの場合、クリップを変更せずConsoleにレポートだけを出力します。（既定：ON。ビルド時に実際に展開を適用するにはOFFにしてください）
- **Include Base lilToon** — 派生シェーダーだけでなく、lilToon本体のマテリアルも拡張先に含めます。（既定：OFF）
- **Exclude Source Objects** — 指定オブジェクト配下のRendererを拡張元から除外します。
- **Exclude Renderers** — 指定したRendererを拡張先から除外します。
- **Exclude Materials** — 指定マテリアルを含むRendererを拡張先から除外します。
- **Exclude Properties** — 指定したプロパティを拡張しません。

## 注意事項

- 手動変換はシーン上のアバターが対象です。プロジェクト内のPrefabアセットを直接選択して実行することはできません。
- `lilToon本体（ベース）` は、シェーダー名または `_lilToonVersion` プロパティで判定し、パッケージまたは `Assets/lilToon/` 配下のシェーダーを優先します。
- lilToon派生シェーダーは、プロジェクト内の配置だけでは判定できない場合があります。
- 同じRendererとプロパティへ複数の拡張元が競合する場合、その対象は適用されません。
- 未検証のプロパティ名の対応がある場合、変換プロファイルで確認できるため、実際のシェーダーでの動作確認が必要です。
- 既存の処理済みControllerを再度検出した場合は、元のControllerへ戻してから変換処理を行います。

## 作者

- nur_ieren
- vor_ges

## ライセンス

このプロジェクトは [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0)（SPDX: `PolyForm-Noncommercial-1.0.0`）で提供します。

- 個人利用、趣味、研究、教育機関・非営利団体・公的機関などでの**非営利目的**の利用・改変・再配布が可能です
- 営利目的での利用（会社の業務での利用など）は許可されません
- 再配布する場合は、ライセンスの条件（または上記 URL）と、下記の `Required Notice` の行を付けてください
- OSI の定義する「オープンソース」ではなく、ソース公開型のライセンスです

`Required Notice: Copyright (C) 2026 vor_ges and nur_ieren`
