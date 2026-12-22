# AI_WORK_GUIDE.md — Lilly Apparel Stat Cloner

> 작업 시작 전 [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 먼저 읽는다. 공통 빌드·경로·버전·CHANGELOG 규칙은 베이스 README가 기준이다.

## 프로젝트 범위

- 모드: Lilly Apparel Stat Cloner
- PackageId: Lilly.ApparelStatCloner
- Assembly: Lilly.ApparelStatCloner.dll
- 대상: RimWorld 1.7
- 복제 범위: 의류 ThingDef만 지원한다. 무기, 건물, 가구, 식물, 일반 아이템 등 다른 ThingDef 유형으로 확장하지 않는다.
- 목적: 선택한 원본 의류 ThingDef를 별도 Def로 복제하고 공통 스탯 및 의류 속성을 적용한다.
- Harmony ID: Lilly.ApparelStatCloner

## 사용자 확정 UI 사양

### 모드 옵션창

- 의류 설정, 스탯 설정, 제작대 설정 버튼을 같은 줄에 나란히 배치한다.
- 각 서브창 프리셋은 독립적으로 저장한다. 의류는 기존 FilterPresets, 스탯은 StatSettingsPresets, 제작대는 RecipeWorkTablePresets를 사용한다.
- 메인 옵션창에 전체 설정 프리셋을 제공한다. GlobalSettingsPresets에 현재 선택 의류, DefName/Label 문자열, StatBase/Factor/Offset, Apparel/Trade Tags, Covered Body Parts, 제작 비용, 제작 작업량 모드/값, 카테고리 교체 옵션, RecipeUserMode 및 RecipeUserDefNames를 스냅샷으로 저장한다. 개별 서브창 프리셋 컬렉션은 전체 스냅샷에 포함하지 않고 보존한다.
- 모드 옵션 메인창은 세로 스크롤바 너비 20px를 콘텐츠 너비에서 제외한다. 버튼·라벨·입력칸은 `viewRect.width`를 기준으로 배치해 스크롤바 아래로 겹치지 않게 한다.
- 버튼 아래에 모드의 목적과 재시작 반영 안내를 표시한다.
- DefName 앞에 붙일 문자열 입력을 제공한다. 기본값은 LillyApparelStatCloner_다.
- Label 뒤에 붙일 문자열 입력을 제공한다. 기본값은 공백-하이픈-공백 Lilly Copy다.
- DefName 문자열은 ASCII 영문자, 숫자, 밑줄만 결과에 반영한다. Label 문자열은 입력한 그대로 사용한다.
- 제작 비용은 모드 옵션에서 관리한다. `UseCustomCost`가 켜지면 `CustomCostMaterials` 목록의 ThingDefName과 개별 수량으로 costList를 대체한다. 기본 목록은 Cloth 1개이며 원본 비용 상속도 선택할 수 있다.
- 제작 작업량도 모드 옵션에서 관리한다. `UseCustomWorkAmount`가 꺼져 있으면 원본 `recipeMaker.workAmount`를 유지하고, 켜져 있으면 `CustomWorkAmount`의 1 이상의 정수값을 복제 의류의 `RecipeMakerProperties.workAmount`에 적용한다. 원본 Def는 수정하지 않으며 `recipeMaker`가 없는 의류에는 적용하지 않는다.
- `costStuffCount`는 `UseCustomCostStuffCount`를 켜면 `CustomCostStuffCount`의 0 이상의 정수값을 적용한다. 기본값은 75이며, 원본 상속을 선택할 수 있다.
- `stuffCategories`는 `UseCustomStuffCategories`를 켜면 `CustomStuffCategoryDefNames`에 저장된 여러 `StuffCategoryDef`를 복제 Def에 적용한다. 기본값은 Fabric과 Leathery이며, 모드 옵션에서 전체 선택/해제 및 개별 체크가 가능하다. 사용자가 모든 카테고리를 해제한 경우 빈 목록을 의도적으로 적용한다. 원본 상속을 선택하면 원본 목록을 유지한다.
- 모드 옵션의 즉시 적용 버튼은 현재 게임에 이미 생성된 복제 의류만 대상으로 제작 재료, `costStuffCount`, `stuffCategories`와 제작 작업량을 갱신한다. 대응하는 `Make_<DefName>` 및 Bulk 레시피의 재료 필터/작업량도 갱신하고 제작대 레시피 캐시를 초기화한다. 새 복제 Def 생성, 이름, 스탯/태그, 제작대 모드 변경은 재시작 대상이며 즉시 적용 버튼이 새 의류를 추가 생성하지는 않는다.
- 재료 선택지는 Item ThingDef 중 의류가 아니고 equipmentType이 None인 항목이다. 같은 재료를 중복 추가하지 않으며 개별 수량은 1 이상의 정수다.
- 구버전 저장 데이터의 `useFixedClothCost`는 새 `useCustomCost`의 기본값으로 사용해 기존 원본 비용 상속 설정을 보존한다.
- 모드 옵션의 `ReplaceThingCategoriesWithLillyCostumesCategory`가 켜지면 복제 ThingDef의 `thingCategories`를 `Lilly_Costumes_Category` 하나만 담은 새 리스트로 교체한다. 원본 Def는 변경하지 않는다. 카테고리 Def가 없으면 경고하고 원본 복제 목록을 유지한다. 기본값은 꺼짐이다.
- `Defs/ThingDefs_Buildings/Lilly_ClothingTable.xml`은 1×1 `WorkTable` 상속 제작대다. 128×128 전용 텍스처는 `Textures/Things/Building/Production/LillyClothingTable.png`를 사용한다. `ThingDef.IsWorkTable` 검색 결과에 자동 포함되며 `RecipeUserDefNames`에 기본 선택으로 추가한다. 기본 레시피 모드 KeepOriginal은 유지하므로 실제 사용은 Add/Replace를 선택해야 한다. 또한 `Patches/WorkGiverDef_ApparelClothingTable.xml`에서 바닐라 `DoBillsMakeApparel`의 `fixedBillGiverDefs`에 이 작업대를 추가한다. `recipeUsers`만 추가하면 Bills 탭에 레시피가 보여도 의류 작업 처리기가 해당 작업대를 검색하지 않아 폰이 작업하지 않는다.
- 레시피 제작대 모드는 `RecipeUserMode`로 저장한다. `KeepOriginal`은 원본 recipeMaker와 제작대 목록 유지, `Add`는 선택한 제작대를 원본 목록에 추가, `Replace`는 선택한 제작대만 사용, `None`은 복제 ThingDef의 `recipeMaker`를 null로 설정해 자동 `Make_<defName>` 레시피 생성을 막는다. `RecipeMakerProperties`와 `recipeUsers`, `defaultIngredientFilter`는 원본과 독립되게 복사한다. 제작대 목록은 `RecipeUserDefNames`에 DefName으로 저장한다. 선택 UI는 전용 `RecipeWorkTableSettingsWindow` 서브창에만 둔다. 이 창의 프리셋은 `RecipeUserMode`와 `RecipeUserDefNames`를 함께 저장하고 `RecipeWorkTablePresets`에 별도 보관한다. 내장 `Lilly_ClothingTable`은 최초 발견 시 한 번만 기본 선택하고 이후 사용자 해제나 프리셋 적용을 덮어쓰지 않는다. 원본 `recipeMaker`가 null이면 Add/Replace로 새 레시피를 임의 생성하지 않고 경고 후 그대로 둔다. 기본값은 KeepOriginal이다.

### 전체 화면 의류 설정창

- 좌측 필터와 중앙 의류 타일의 2단 구성이다.
- 필터는 화면 너비 약 1/6, 의류 목록은 나머지 약 5/6을 사용한다. 작은 해상도에서는 필터 최소 너비를 우선한다.
- 의류 설정창에는 우측 공통 설정 패널이 없다. 의류 공통 설정은 별도 스탯 관리 창으로 이동한다.
- 중앙은 64×64 타일을 사용하며 타일 전체가 선택 영역이다.
- 중앙 검색은 표시 이름, DefName, 출처 모드 이름, PackageId를 검색한다.
- 전체 선택 수, 현재 필터 결과 수, 현재 결과 중 선택 수를 별도로 표시한다.
- 필터 결과 전체 선택, 필터 결과 선택 해제, 전체 선택 해제를 제공한다.
- 필터는 선택 상태를 변경하지 않는다. 필터 해제/변경만으로 기존 선택이 해제되어서는 안 된다.

### 필터 규칙

- 출처 모드: ThingDef.modContentPack 기준. 표시 이름은 모드 이름, 식별 키는 PackageId 우선.
- 의류 카테고리: ThingDef.thingCategories. 상위 ThingCategoryDef도 계층 경로로 표시하고, 상위 카테고리를 선택하면 하위 카테고리 의류까지 포함한다.
- Apparel Tags: ThingDef.apparel.tags.
- Trade Tags: ThingDef.tradeTags.
- 착용 부위: ThingDef.apparel.bodyPartGroups.
- 착용 레이어: ThingDef.apparel.layers.
- 같은 그룹 안의 다중 선택은 OR, 그룹 사이에는 AND를 적용한다.
- 선택만 필터는 현재 선택된 복제 대상만 표시한다.
- 각 필터 항목에 전체 의류 수와 현재 선택된 의류 수를 표시한다.
- 필터 초기화와 필터 프리셋 저장/적용/삭제를 제공한다.
- 필터 프리셋은 ModSettings에 저장한다.

### 제작대 설정 서브창

- 모드 옵션창의 제작대 설정 버튼으로 연다. 레시피 모드 라디오와 전체 제작대 검색/체크 목록을 이 창에서만 제공한다.
- 현재 레시피 모드와 선택한 제작대 DefName 목록을 하나의 프리셋에 저장한다. 프리셋 저장/적용/삭제를 제공한다.
- 검색 결과 전체 선택/해제는 현재 필터된 항목에만 적용한다.
- 제작대 프리셋은 `RecipeWorkTablePresets`에 보관하며 다른 서브창 프리셋과 섞지 않는다.
- 내장 `Lilly_ClothingTable` 기본 선택은 한 번만 수행하고, 이후 사용자의 명시적 해제를 다시 덮어쓰지 않는다.

### 별도 스탯 관리 창

- 모드 옵션창의 의류 설정 버튼 오른쪽에 스탯 설정 버튼을 둔다.
- 스탯 설정 버튼은 전체 화면 StatSettingsWindow를 연다.
- 스탯 창은 가로 8등분 비율로 구성한다. 모드 목록 1칸, 통합 스탯 설정 4칸, Apparel Tags 1칸, Trade Tags 1칸, Covered Body Parts 1칸 순서다.
- 스탯 열의 가로 너비 가중치는 Base 1, Factor 1, Offset 1, 항목명 3이다. 표시 순서는 Base → Factor → Offset → 항목명이며 항목명은 한 줄로 표시한다. 기존 항목명 열의 정확히 2배 너비를 확보한다.
- 통합 스탯 영역은 Base / Factor / Offset / 항목명의 4개 열이다. 각 StatDef를 한 번만 표시하고 Base, Factor, Offset을 같은 행에서 독립 체크박스 + 숫자 입력으로 편집한다. 항목명은 Offset 오른쪽에 한 줄로 표시하고 DefName과 설명은 툴팁에 둔다. 세 설정의 기존 저장 리스트와 값은 각각 유지한다.
- 모드 목록의 선택은 통합 스탯 목록 전체에 적용하고, 검색은 표시 이름 / StatDefName / 설명과 AND로 결합한다. StatDef 출처 모드를 세 스탯 열에서 별도로 고르는 UI를 만들지 않는다.
- 오른쪽 Apparel Tags / Trade Tags / Covered Body Parts는 각각 1칸 너비의 독립 패널 및 스크롤 영역이다. Apparel Tags는 문자열 추가/수정/삭제, Trade Tags와 Body Parts는 체크 목록 및 전체 선택/전체 해제를 제공한다. Covered Body Parts는 `BodyPartGroupDef.modContentPack`의 PackageId 기준 모드 헤더로 그룹화하고 접기/펼치기를 지원한다. 제작 비용은 모드 옵션에서 관리한다.
- 스탯 프리셋은 Base/Factor/Offset, ApparelTags, TradeTags/DisabledTradeTags, BodyPartGroupNames/DisabledBodyPartGroupNames, 선택 모드·검색 및 접힌 분류/모드 그룹 상태를 저장한다.
- Stat Bases는 `StatBaseSettings`에 StatDef별 Enabled/Value를 저장한다. 활성화된 항목만 복제 ThingDef의 `statBases`에서 기존 StatModifier 값을 교체하거나 새 항목으로 추가한다. 비활성 항목은 원본 `statBases` 값을 유지한다. 원본 Def는 변경하지 않는다.
- 스탯 항목명은 번역 표시 이름만 한 줄로 표시하고, StatDefName과 설명은 툴팁에 표시한다.
- 각 스탯 툴팁에 번역 표시 이름, 정확한 StatDefName, 적용 방식, StatDef.description을 표시한다.
- 통합 StatDef 목록 검색은 표시 이름, DefName, 설명을 대상으로 하며 선택 모드와 AND로 결합한다.
- StatDef는 통합 목록에 한 번만 나타낸다. Base/Factor/Offset 설정 객체는 StatDefName으로 연결하며, UI에서 세 설정값과 활성 상태를 한 행에 나란히 표시한다.
- 모드 목록은 StatDef.modContentPack의 PackageId를 식별자로 사용한다. 전체 모드와 개별 모드 선택을 제공하며 현재 선택은 통합 StatDef 목록 전체에 적용한다. 세 스탯 유형별로 별도 모드 필터를 두지 않는다.
- 기존에 저장된 각 StatValueSetting 목록 안에서 동일한 StatDefName이 중복된 경우 첫 번째 항목을 보존하고 나머지를 제거한다. 서로 다른 Base/Factor/Offset 목록 간의 값은 합치지 않고 독립 보존한다.
- 통합 StatDef 목록은 먼저 `StatDef.category`가 참조하는 `StatCategoryDef`별로 그룹화한다. 분류 헤더는 `displayOrder`, 표시 이름, DefName 순으로 정렬하고 클릭으로 접기/펼치기를 제공한다. 현재 모드 필터와 검색이 적용된 StatDef만 각 그룹의 개수와 항목에 포함한다. 모드가 추가한 StatCategoryDef도 자동으로 포함하며 category가 없거나 Def를 찾을 수 없는 항목은 `미분류` 그룹에 넣는다. 설정 편집기이므로 `displayAllByDefault` 값과 관계없이 저장된 모든 StatDef를 표시한다.
- 각 분류 안에서는 표시 이름으로 1차 정렬하고, 이름이 같으면 StatDefName으로 2차 정렬한다. 동률 비교 결과가 0으로 끝나지 않도록 마지막에는 Ordinal 비교를 적용해 동일 이름 항목의 순서를 고정한다.
- 숫자 입력은 `GUI.SetNextControlName`에 Base/Factor/Offset 구분자와 StatDefName을 결합한 고유 이름을 지정한다. 같은 행에서 입력 필드의 키보드 포커스가 섞이지 않도록 유지한다.
- 활성화된 Base/Factor/Offset 항목 수를 표시한다. 각 StatCategoryDef 헤더에는 현재 모드/검색 필터를 통과한 항목 중 Base, Factor, Offset 각각 활성화된 수를 별도로 표시한다.
- Stat Bases/Factor/Offset, UseCustomCost, CustomCostMaterials, ApparelTags, TradeTags, BodyPartGroupNames는 선택 의류마다 다른 값이 아니라 생성되는 모든 복제 의류에 공통 적용되는 전역 설정이다.
- TradeTags는 추가 태그 목록이며 기본값은 빈 목록(전체 미선택)이다. CloneThingDef가 원본 ThingDef.tradeTags를 복사하므로 원본 태그는 유지되고, 사용자가 TradeTags 설정에서 직접 체크한 태그만 추가된다. 기본 설정 초기화에서 모든 발견 태그를 자동으로 선택하거나 새로 발견된 태그를 자동 추가하지 않는다. 이전 버전의 자동 전체 선택 상태만 1회 마이그레이션하며, 기존 사용자 선택/사용자 지정 태그는 가능한 한 보존한다.
- Stat Bases는 ThingDef.statBases에 직접 저장한다. Stat Factor는 RimWorld 1.7에서 네이티브 의류 필드가 아니므로 기존 ApparelStatFactorsExtension과 Harmony 패치를 유지한다. 통합 UI는 저장 구조를 바꾸지 않고 각 StatDefName에 해당하는 세 설정 객체를 한 행에 연결해 표시한다.
- StatSettingsWindow의 Trade Tags와 Covered Body Parts 체크 목록에는 각 목록별 `전체 선택` / `전체 해제` 버튼을 둔다. Apparel Tags는 수동 입력 태그 목록이므로 개별 추가/삭제 UI를 유지한다.
- Covered Body Parts는 Def.modContentPack의 PackageId 기준으로 모드별 접이식 헤더를 표시한다. 전체 선택/해제는 접힌 그룹을 포함한 전체 BodyPartGroupDef에 적용한다.
- StatSettingsPresets는 Base/Factor/Offset, 세 태그 설정, 모드 검색 및 접힌 StatCategoryDef/BodyPartGroup 모드 헤더 상태를 저장한다.
- CategoryStatSettingsPresets는 StatCategoryDef별 Base/Factor/Offset 설정만 독립 저장한다. 카테고리 헤더 오른쪽 초기화는 해당 category의 StatDef만 대상으로 Base=0, Factor=1, Offset=0, 모두 비활성으로 복구한다. 카테고리 프리셋 이름은 StatSettingsWindow 상단 statPresetName 입력을 공유하되 데이터는 전체 스탯 프리셋과 분리한다.

## 주요 파일

| 경로 | 역할 |
|---|---|
| Source/LillyApparelStatClonerMod.cs | 모드 옵션 UI, 제작 설정 즉시 적용 명령, 이름 접두사/접미사 및 비용·작업량·Stuff 속성 |
| Source/Settings/ApparelClonerSettings.cs | DefName/Label 문자열, 전역 설정, 제작 작업량 및 Stuff 속성 설정 저장 |
| Source/Settings/GlobalSettingsPreset.cs | 메인 옵션과 모든 설정창의 현재 활성 설정을 담는 전체 프리셋 스냅샷 |
| Source/Settings/ApparelFilterPreset.cs | 필터 조합 저장 객체 |
| Source/Settings/StatValueSetting.cs | StatDef별 Stat Bases/Factor/Offset 사용 여부와 숫자 저장 |
| Source/Settings/ApparelCostSetting.cs | 제작 재료 ThingDefName과 개별 수량 저장 |
| Source/Generation/ApparelDefGenerator.cs | 의류 ThingDef 생성, 제작 설정 즉시 갱신, 기존 제작 레시피 재료 필터·작업량 및 제작대 캐시 갱신 |
| Patches/WorkGiverDef_ApparelClothingTable.xml | DoBillsMakeApparel의 fixedBillGiverDefs에 전용 의류 제작대 등록 |
| Source/Generation/ApparelTradeTagUtility.cs | 상인 StockGenerator에서 Trade Tags 수집 |
| Source/Defs/ApparelStatFactorsExtension.cs | 의류 Stat Factor 저장 |
| Source/Patches/StatWorker_ApparelFactorsPatch.cs | 착용 의류의 Stat Factor 적용 |
| Source/Patches/StorageSettings_ClonedApparelFilterPatch.cs | 기존 저장소 필터에 원본 의류의 허용 상태를 복제하고 복제 의류별 개별 차단 상태를 저장 |
| Source/Initialization/ApparelDefBootstrap.cs | Def 로딩 후 저장 설정을 바탕으로 복제 Def 생성 |
| Source/UI/ApparelClonerWindow.cs | 2단 전체 화면 UI, 필터 및 의류 선택 |
| Source/UI/StatSettingsWindow.cs | 모드 목록 + 단일 StatDef 테이블(Base/Factor/Offset) + 3개 태그 패널을 1:4:1:1:1 비율로 표시 |
| Source/UI/StatPreviewWindow.cs | 임시 성인 인간형 폰과 임시 의류를 사용해 Pawn 통계 전후 및 의류 자체 스탯을 비교 |
| Source/UI/RecipeWorkTableSettingsWindow.cs | 레시피 제작대 모드, 제작대 선택 및 전용 프리셋 서브창 |
| Source/Settings/StatSettingsPreset.cs | 스탯/태그 및 분류 접힘 상태 프리셋 |
| Source/Settings/CategoryStatSettingsPreset.cs | StatCategoryDef별 Base/Factor/Offset 프리셋 |
| Source/Settings/RecipeWorkTablePreset.cs | 레시피 모드 및 제작대 선택 목록 프리셋 |

## 구현상 중요한 점

- 원본 Def를 수정하지 않는다. 선택한 원본 의류 ThingDef를 settings.EffectiveDefNamePrefix + source.defName으로 복제한다.
- 생성 Label은 원본 Label 뒤에 settings.EffectiveLabelSuffix를 붙인다.
- 현재 모드의 생성 Def는 modContentPack == mod.Content로 원본 목록과 생성 대상에서 제외한다.
- 충돌하는 DefName을 덮어쓰거나 숫자를 덧붙여 임의로 바꾸지 않는다. 경고 로그를 남기고 건너뛴다.
- ThingDef와 ApparelProperties를 얕은 복제한 뒤 변경할 목록(statBases, equippedStatOffsets, tradeTags, thingCategories, costList, modExtensions, apparel.tags, apparel.bodyPartGroups, apparel.layers, 관련 목록)은 새 리스트로 구성한다.
- 생성 Def는 DefDatabase<ThingDef>.Add로 등록한다. 기존 Def의 shortHash를 복사하지 않고 생성 DefName으로 고유 shortHash를 계산한 뒤 InitializeShortHashDictionary를 갱신한다.
- ShortHashGiver.GiveAllShortHashes()를 다시 호출하지 않는다.
- RimWorld 1.7 ThingDef의 equippedStatOffsets를 Offset에 사용한다. Stat Factor는 ApparelStatFactorsExtension에 저장하고 Harmony postfix에서 적용한다.
- Trade Tags의 자동 발견은 기존 ApparelTradeTagUtility 구현을 유지한다.
- 전용 의류 작업대는 `RecipeMakerProperties.recipeUsers`뿐 아니라 바닐라 `DoBillsMakeApparel.fixedBillGiverDefs`에도 등록해야 한다. 전자는 작업 지시의 레시피 표시/허용 작업대를, 후자는 폰이 의류 제작 작업 대상으로 검색할 건물을 결정한다. 둘 중 하나만 설정하면 레시피가 표시되더라도 실제 작업이 시작되지 않을 수 있다.
- 복제 Def는 `LongEventHandler.ExecuteWhenFinished` 시점에 등록한다. 기본 Def 로딩 이후 생성하기 때문에 `DefDatabase<ThingDef>.Add`만으로는 보관 필터의 `ThingCategoryDef.childThingDefs`와 `SortedChildThingDefs`/`allChildThingDefsCached`가 갱신되지 않는다. 생성한 각 복제 의류를 할당된 `ThingCategoryDef.childThingDefs`에 중복 없이 추가하고, 해당 카테고리 및 모든 상위 카테고리에 `ResolveReferences()`를 호출해 정렬 목록과 하위 항목 캐시를 다시 만든다. 이어서 `StorageSettings.ResetStaticData()`를 호출해 `EverStorableFixedSettings` 캐시를 무효화한다. `ThingCategoryNodeDatabase.FinalizeInit()` 전체를 다시 호출하면 기존 childCategories/childThingDefs가 중복 등록될 수 있으므로 재호출하지 않는다. 기존 `StorageSettings.filter`는 개별 `ThingDef` 허용 HashSet을 저장하므로 카테고리 갱신만으로 이미 저장된 저장소 필터가 새 복제 의류를 자동 허용하지 않는다. `StorageSettings.ExposeData` Postfix에서 `PostLoadInit` 시 원본 의류가 허용되어 있고 복제 의류가 아직 허용되지 않았다면 복제 의류도 허용 목록에 추가한다. 사용자가 복제 의류를 개별 차단한 상태는 `StorageSettings` 노드의 별도 Def 목록으로 저장해 재로드 때 자동 허용으로 덮어쓰지 않는다. `ThingFilter.SetAllow(ThingDef,bool)`로 개별 차단 상태를 기록하고 `CopyAllowancesFrom` 시 차단 목록도 복사한다. 일반 `DefGenerator.GenerateImpliedDefs_PreResolve` 단계가 이미 지나갔으므로, `ApparelDefGenerator.Generate`는 `RecipeDefGenerator.ImpliedRecipeDefs()`를 다시 열거해 생성 의류를 결과물로 하는 RecipeDef만 `DefGenerator.AddImpliedDef<RecipeDef>`로 추가 등록하고 즉시 `ResolveReferences()`를 호출한다. 이후 `ThingDef.allRecipesCached`를 반사로 초기화해 제작대의 `AllRecipes`가 갱신되게 한다. `recipeMaker == null`인 복제 의류에는 자동 제작 RecipeDef가 만들어지지 않는다. 설정 변경은 다음 게임 시작부터 적용한다. 실행 중 등록된 Def를 제거하거나 덮어쓰지 않는다.
- UI 네임스페이스 안에서 게임의 정적 UI 타입을 참조할 때는 global::Verse.UI처럼 완전 수식 이름을 사용한다.
- 필터는 UI에 보이는 항목만 바꾼다. 필터 조작으로 복제 대상 선택 목록을 변경하지 않는다.
- 필터 카운트는 창 생성 시 전체 의류를 한 번 순회해 사전 색인한다. GUI 프레임마다 개별 필터 키마다 allApparel 전체를 LINQ Count로 순회하지 않는다.
- 선택 카운트 색인은 의류 선택 상태가 바뀐 경우에만 재생성한다. 선택 이름 조회는 HashSet을 사용한다.
- 메인 의류 검색 결과는 검색/필터/선택 조건 변경 시에만 재계산하고 매 OnGUI 호출마다 LINQ 파이프라인을 재실행하지 않는다.
- 좌측 필터와 중앙 의류 타일 렌더링은 스크롤 뷰포트와 교차하는 행만 실제 위젯/툴팁/텍스처를 그린다. 화면 밖 항목은 높이와 인덱스만 계산한다.

## 폰 통계 미리보기 서브창

- 접근 위치: StatSettingsWindow 제목 오른쪽 위의 "통계 미리보기" 버튼. 별도의 독립 Window StatPreviewWindow를 연다.
- 대상 의류: ApparelClonerSettings.SelectedThingDefNames 안의 원본 의류만 선택 목록으로 제공한다. 첫 번째 유효 의류를 기본값으로 선택한다.
- 기준 폰: PawnKindDefOf.Colonist로 생성하는 성인 인간형 테스트 폰. Rand seed를 격리하고 고정 성별(남성), 생물학/연대기 나이 25, 이념/백스토리/장비 없음, 나이 특성 0으로 만든다. Faction은 null, Context는 NonPlayer다.
- 테스트 폰은 창 인스턴스당 한 번만 생성한다. 선택 의류 변경/재계산 때에는 기존 테스트 Apparel만 제거하고 동일한 테스트 폰을 재사용한다. 창 닫기에서 임시 Apparel과 폰을 Destroy한다.
- Pawn 통계는 StatDef.showOnPawns, showOnHumanlikes, showOnNonWildManHumanlikes가 참이고 alwaysHide가 아닌 항목을 대상으로 한다. 각 스탯은 테스트 폰의 StatWorker.GetValue(StatRequest.For(pawn), true) 결과를 착용 전/후로 보관한다. 실제 의류 장착 중의 바닐라 StatPart/StatWorker 경로를 사용하므로 Factor Harmony 패치도 실제 장비 계산 경로를 거친다.
- 의류 자체 스탯 탭은 showOnNonWorkTables 통계를 대상으로 원본 ThingDef과 설정을 반영한 미등록 임시 ThingDef를 StatRequest.For(BuildableDef, stuff, QualityCategory.Normal)로 비교한다. 의류 자체 값은 폰의 최종 능력치와 구분한다.
- 미리보기 Def 생성은 ApparelDefGenerator.CreatePreviewApparelDef를 사용한다. 기존 CloneThingDef 경로를 이용하되 Base/Factor/Offset/BodyPartGroups만 적용한다. DefDatabase.Add, PostSetIndices, shortHash 재할당, ThingCategory/Recipe/Storage 캐시 갱신을 호출하지 않는다.
- 임시 의류는 원본의 기본 stuff를 사용한다. Stuffable 의류에서 기본 재료를 찾지 못하면 실패 상태를 표시한다.
- 검색은 표시 이름/DefName/설명, 카테고리는 StatDef.category 및 StatCategoryDef.displayOrder 기준이다. 변화 있는 항목만 필터와 카테고리 접기/펼치기를 제공한다.
- 미리보기는 ModSettings의 현재 메모리 값을 읽는다. 저장된 값뿐 아니라 설정창에서 아직 입력 중인 값도 계산한다. 다시 계산 버튼으로 재적용한다.
- 미리보기 창은 실제 폰/원본 Def/생성 Def를 수정하지 않으며, 테스트 폰을 맵이나 WorldPawns에 등록하지 않는다. PawnGenerator의 NonPlayer 생성 경로 및 현재 시나리오 알림은 게임 API를 통해 실행되므로, 별도 검증 시 커스텀 Scenario 호환성을 확인한다.

## 검증 및 인수인계 규칙

- 실제 컴파일은 사용자의 RimWorld 1.7 DLL과 .NET SDK 10 환경에서 Build.bat으로 검증한다. 컴파일하지 않은 상태에서 성공했다고 보고하지 않는다.
- 검증 스크립트는 검사만 수행하고 자동 빌드를 실행하지 않는다.
- 모든 커밋은 CHANGELOG.txt를 갱신한다.
- About/About.xml의 PATCH 버전은 누적 Git 커밋 수와 일치시킨다. 기능 추가/삭제 시 MINOR를 올린다.
- 다음 AI는 이 문서와 README.MD, [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 먼저 읽는다.

## 검증 필요 항목

- 기존 저장 구역/저장 건물의 필터에서 원본 의류 허용 상태가 복제 의류에 이관되는지 확인
- 복제 의류를 저장 필터에서 개별 차단한 뒤 저장/재로드해 차단 상태가 유지되는지 확인
- 저장 필터 복사/저장고 그룹 설정 복사 시 개별 차단 상태가 유지되는지 확인
- `Lilly_ClothingTable`에서 복제 의류 작업 지시 추가 후 폰이 실제로 작업을 시작하는지 확인
- UI 패널 최소 너비 및 작은 해상도의 레이아웃
- DLC/모드의 출처 PackageId 표기
- ThingCategoryDef, Apparel Tags, Trade Tags, BodyPartGroupDef, ApparelLayerDef 필터의 실제 데이터 완전성
- 필터 프리셋 저장/불러오기
- DefName 접두사 및 Label 접미사 변경 후 복제 Def 생성
- StatDef 툴팁과 현지화 중복 이름 구분
- shortHash 초기화 및 의류 후보 캐시 갱신
- 통계 미리보기의 폰 기준값/의류 착용 후 값, Factor와 Offset 반영, Stuffable 의류의 기본 재료 처리
- 미리보기 창 종료 후 임시 폰/의류가 정리되고 WorldPawns/맵/실제 정착민에 남지 않는지
- 커스텀 Scenario에서 NonPlayer 폰 생성 알림의 부작용 여부

## 참조

- [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)
- [LillyDress Apparel_Base.xml](https://github.com/RimWorldLilly/LillyDress/blob/main/Defs/Apparel/Apparel_Base.xml)
- [RimWorldLib Assembly-CSharp source](https://github.com/RimWorldLilly/RimWorldLib/tree/main/Assembly-CSharp)
