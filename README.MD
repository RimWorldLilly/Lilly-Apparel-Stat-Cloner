# Lilly Apparel Stat Cloner

RimWorld 1.7 모드. 선택한 **의류 ThingDef만** 복제하고 공통 Stat Bases/Factor/Offset, Apparel Tags, Trade Tags, Covered Body Parts 및 제작 비용을 적용합니다. 무기·건물·가구 등 다른 ThingDef 유형은 대상이 아닙니다.

## 모드 옵션

모드 옵션 화면에서 다음 값을 설정합니다.

- **Def 이름 앞에 추가할 문자열**: 기본값은 LillyApparelStatCloner_ 입니다. 생성 DefName 앞에 붙습니다. DefName에는 ASCII 영문자, 숫자, 밑줄만 반영됩니다.
- **Label 뒤에 추가할 문자열**: 기본값은 공백-하이픈-공백 Lilly Copy 입니다. 원본 표시 이름 뒤에 그대로 붙습니다.
- **의류 설정 열기**: 전체 화면 의류 복제 설정 창을 엽니다.
- **스탯 설정**: 전체 화면 통합 설정 창을 엽니다. 왼쪽에서 StatDef 출처 모드를 선택하고, 각 StatDef를 한 번만 표시한 동일 행에서 Base / Factor / Offset을 독립적으로 체크하고 편집합니다. 오른쪽에는 Apparel Tags, Trade Tags, Covered Body Parts 패널이 각각 표시됩니다.
- **제작 비용**: 복제 의류에 적용할 재료와 수량을 직접 설정하거나 원본 의류의 비용을 상속합니다. 기본 직접 비용은 Cloth 1개입니다.
- **카테고리 교체**: 체크하면 복제 의류의 `thingCategories`를 `Lilly_Costumes_Category` 하나로 교체합니다. 기본값은 해제이며, 해제 시 원본 카테고리를 유지합니다.
- **전용 의류 제작대**: 1×1 크기의 `Lilly_ClothingTable`을 Production 메뉴에 추가합니다. 나무 35개와 강철 5개로 건설하며 전용 128×128 텍스처를 사용합니다. 레시피 제작대 선택 목록에도 자동으로 나타나고 기본 선택 항목으로 체크됩니다. 바닐라 의류 제작 작업 처리기 `DoBillsMakeApparel`의 작업 대상 목록에도 패치로 등록하므로 폰이 실제 의류 제작 작업을 수행할 수 있습니다.
- **레시피 제작대**: 원본 제작대 설정 유지, 선택 제작대 추가, 선택 제작대만 사용(교체), 자동 제작 레시피 없음 중 하나를 선택합니다. 추가/교체를 선택하면 현재 로드된 모든 모드의 제작대를 검색해 여러 개를 선택할 수 있습니다. 원본에 레시피 설정이 없는 의류에는 새 레시피를 임의로 만들지 않습니다.

이름 변경은 게임 재시작 후 생성되는 복제 Def에 반영됩니다. 기존 생성 Def와 같은 이름이 이미 있으면 중복 생성하지 않고 로그에 경고를 남깁니다.

## 의류 설정창

화면은 좌측 필터 약 1/6, 의류 타일 목록 약 5/6의 2단 구성입니다. 낮은 해상도에서는 필터 최소 너비를 적용합니다. Apparel Tags, Trade Tags, Covered Body Parts는 별도 스탯 관리 창에서 관리하고, 제작 비용은 모드 옵션에서 관리합니다.

### 필터

- 출처 모드: ThingDef의 ModContentPack 이름으로 표시하고 PackageId를 식별 키로 사용합니다.
- 카테고리: 의류 ThingDef의 thingCategories. 상위 카테고리 경로도 표시하며 상위 카테고리 선택은 하위 항목에 적용됩니다.
- Apparel Tags / Trade Tags: 원본 의류 Def에 등록된 태그.
- 착용 부위: apparel.bodyPartGroups.
- 착용 레이어: apparel.layers.
- 같은 그룹 안의 다중 선택은 OR, 서로 다른 그룹은 AND로 결합합니다.
- 선택만 보기, 필터 초기화, 현재 필터 조합 저장/적용/삭제를 지원합니다.
- 필터 항목에는 해당 조건에 속한 의류의 전체 수와 선택 수가 표시됩니다.
- 필터 카운트와 메인 의류 검색 결과는 캐시되며, 선택/검색/필터 조건 변경 때만 갱신됩니다.
- 좌측 스크롤 필터와 중앙 의류 타일은 화면에 보이는 행만 렌더링합니다.

필터는 표시 결과만 변경하며, 기존 복제 대상 선택을 해제하지 않습니다.

### 의류 선택

- 검색은 표시 이름, DefName, 출처 모드 이름, PackageId를 대상으로 합니다.
- 타일/클릭 영역은 128×128 px입니다.
- 전체 선택 수, 현재 검색/필터 결과 수, 결과 중 선택 수를 표시합니다.
- 필터 결과 전체 선택, 필터 결과 선택 해제, 전체 선택 해제를 제공합니다.

### 별도 스탯 및 의류 태그 설정 창

- 전체 화면을 가로 8등분 비율로 구성합니다. 왼쪽부터 모드 목록 1칸, 통합 스탯 설정 4칸, Apparel Tags 1칸, Trade Tags 1칸, Covered Body Parts 1칸입니다.
- 통합 스탯 영역은 항목명 / Base / Factor / Offset의 4개 열로 구성합니다. 각 StatDef는 한 번만 표시하고 같은 행에서 Base, Factor, Offset을 각각 체크하고 숫자를 입력합니다.
- Base, Factor, Offset의 활성 상태와 숫자는 서로 독립적으로 저장됩니다. 기존 설정값을 유지한 채 UI만 통합합니다.
- 맨 왼쪽 모드 목록에서 전체 모드 또는 StatDef를 정의한 모드를 선택합니다. 이 선택은 통합 스탯 목록 전체에 적용됩니다.
- 검색은 번역된 표시 이름, 정확한 StatDefName, 설명을 대상으로 하며 현재 선택한 모드 필터와 함께 적용됩니다.
- 스탯 분류는 `StatDef.category`가 참조하는 실제 `StatCategoryDef`를 기준으로 자동 구성합니다. 바닐라와 DLC뿐 아니라 다른 모드가 추가한 분류도 포함하며, `displayOrder` 순서로 헤더를 배치하고 헤더를 클릭해 접거나 펼칠 수 있습니다. category가 없는 항목은 `미분류`에 표시합니다. 현재 모드 선택 및 검색 필터는 분류 안의 항목에도 그대로 적용됩니다.
- 스탯 이름에는 번역 표시 이름과 [StatDefName]을 함께 표시하고, 툴팁에는 설명을 표시합니다.
- 오른쪽 세 개의 태그 패널은 독립적인 스크롤 영역입니다. Apparel Tags는 직접 추가/수정/삭제하고, Trade Tags와 Covered Body Parts는 개별 체크 및 전체 선택/전체 해제를 제공합니다.
- Trade Tags는 기본적으로 추가 태그를 하나도 선택하지 않습니다. 복제 의류는 원본 의류의 tradeTags를 그대로 상속하며, 여기서 선택한 태그만 추가합니다.
- 제작 비용은 모드 옵션에서 관리합니다. 직접 설정 모드에서는 여러 종류의 재료를 추가하고 재료별 정수 수량을 지정할 수 있습니다. 기본값은 Cloth × 1이며 원본 costList 상속도 선택할 수 있습니다.

## 전용 의류 제작대

`Lilly_ClothingTable`은 1×1 크기의 독립 제작대입니다. Production 건설 메뉴에서 배치할 수 있으며, 복제 의류의 레시피 제작대 설정에서 선택할 수 있습니다. 기본적으로 제작대 선택 목록에 미리 체크되지만, 실제 복제 의류에 적용하려면 `선택한 제작대 추가` 또는 `선택한 제작대로 교체` 모드를 선택해야 합니다. 원본 유지 모드에서는 원본 의류의 제작대 목록을 그대로 사용합니다. 또한 `Patches/WorkGiverDef_ApparelClothingTable.xml`이 `DoBillsMakeApparel.fixedBillGiverDefs`에 새 작업대를 추가합니다. `recipeUsers`는 작업 지시에서 사용할 제작대를 지정하고, `fixedBillGiverDefs`는 폰의 의류 작업 처리기가 검색할 실제 작업대를 지정하므로 두 곳 모두 필요합니다.

## 저장 및 생성 시점

선택 대상, 공통 설정, 필터 프리셋, DefName 접두사, Label 접미사는 ModSettings에 저장됩니다. 복제 Def는 게임 시작 시 등록됩니다. 설정을 변경한 뒤에는 게임을 재시작해야 합니다.

원본 Def는 수정하지 않습니다. 카테고리 교체와 레시피 제작대 변경도 복제 Def에만 적용됩니다. 복제 Def는 기본 Def 로딩이 끝난 뒤 생성되므로, 생성 직후 `ThingCategoryDef.childThingDefs` 및 상위 카테고리 캐시를 갱신하고 `StorageSettings.ResetStaticData()`를 호출해 신규 보관 필터의 목록에도 반영합니다. 기존 저장 구역/저장 건물의 필터는 원본 `ThingDef`의 허용 여부를 복제 의류에 이관합니다. 복제 의류를 개별 차단한 상태는 저장 필터에 별도로 기록해 재시작 후에도 유지하며, 필터 복사 시 해당 차단 설정도 함께 복사합니다. 레시피 제작대 옵션의 기본값은 원본 설정 유지입니다. `Lilly_Costumes_Category` Def를 찾지 못하면 원본 카테고리를 유지하고 경고합니다. 현재 생성 이름이 이미 존재하면 충돌하는 Def를 덮어쓰지 않고 건너뜁니다.

## 빌드

모드 루트에서 Build.bat을 실행합니다. .NET SDK 10, RimWorld 1.7 게임 루트 DLL 및 Harmony 3.0 참조가 필요합니다. 경로 및 빌드 규칙은 [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 따릅니다.

실제 컴파일 및 인게임 검증은 사용자 환경의 RimWorld 1.7 설치에서 수행해야 합니다.
