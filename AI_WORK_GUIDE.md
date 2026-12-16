# AI_WORK_GUIDE.md — Lilly Apparel Stat Cloner

> 작업 시작 전 [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 먼저 읽는다. 공통 빌드·경로·버전·CHANGELOG 규칙은 베이스 README가 기준이다.

## 프로젝트 개요

- 모드 이름: Lilly Apparel Stat Cloner
- PackageId: `Lilly.ApparelStatCloner`
- Assembly: `Lilly.ApparelStatCloner.dll`
- 대상 게임: RimWorld 1.7
- 목적: 사용자가 선택한 기존 의류 ThingDef를 런타임에 복제하고 공통 스탯 및 의류 속성을 추가 적용한다.
- Harmony ID: `Lilly.ApparelStatCloner`

## 사용자 확정 UI 사양

- 모드 설정에서 전체 화면 창을 연다.
- 왼쪽 약 2/3는 모든 의류를 64×64 픽셀 타일로 보여주는 그리드다. 타일 전체가 클릭/선택 영역이며 별도 이름 라벨은 표시하지 않고 툴팁에 라벨과 DefName을 표시한다.
- 왼쪽 검색은 라벨과 DefName을 대소문자 구분 없이 실시간 필터링한다.
- 검색 중에도 선택 상태를 유지한다. 검색 결과 전체 선택과 전체 해제를 제공한다.
- 오른쪽 약 1/3은 선택된 의류에 공통 적용할 설정이며 독립 스크롤을 사용한다.
- 우측 설정은 Stat Factor, Stat Offset, Apparel Tags, Trade Tags, Covered Body Parts, Costs다.
- Costs 기본값은 Cloth × 1이며 원본 costList 상속 모드도 제공한다.
- 설정은 ModSettings에 저장하며 다음 게임 시작 때 생성 Def에 적용한다.

## 주요 파일

| 경로 | 역할 |
|---|---|
| `Source/LillyApparelStatClonerMod.cs` | 모드 진입점, Harmony 초기화, 옵션 화면 진입 |
| `Source/Settings/ApparelClonerSettings.cs` | 게임 전역 설정 저장 및 기본값 구성 |
| `Source/Settings/StatValueSetting.cs` | StatDef별 선택 여부와 숫자 저장 |
| `Source/Generation/ApparelDefGenerator.cs` | ThingDef 얕은 복제, 속성별 독립 리스트 구성, DefDatabase 등록 |
| `Source/Generation/ApparelTradeTagUtility.cs` | 상인 StockGenerator에서 태그 수집 |
| `Source/Defs/ApparelStatFactorsExtension.cs` | 바닐라 ThingDef에 없는 의류 Stat Factor 데이터 |
| `Source/Patches/StatWorker_ApparelFactorsPatch.cs` | 착용 중인 의류의 Stat Factor 반영 |
| `Source/Initialization/ApparelDefBootstrap.cs` | Def 로딩 후 저장 설정을 바탕으로 복제 Def 생성 |
| `Source/UI/ApparelClonerWindow.cs` | 전체 화면 선택/설정 UI |
| `Build.bat` | .NET 10 Release 빌드 |

## 구현상 중요한 점

- `Lilly.ApparelStatCloner.UI`처럼 `UI`로 끝나는 네임스페이스 안에서는 게임의 정적 UI 클래스가 네임스페이스 이름에 가려질 수 있다. 화면 크기 등 게임 UI 전역 멤버를 참조할 때는 `UI.screenWidth` 대신 `global::Verse.UI.screenWidth`처럼 완전 수식 이름을 사용한다. `ApparelClonerWindow.cs`의 전체 화면 크기 참조도 이 규칙을 따른다.

- 원본 Def를 수정하지 않는다. 선택한 원본 Def를 `LillyApparelStatCloner_` 접두사로 복제한다.
- `ThingDef`와 `ApparelProperties`를 얕은 복제한 뒤 변경할 목록(`statBases`, `equippedStatOffsets`, `tradeTags`, `costList`, `modExtensions`, `apparel.tags`, `apparel.bodyPartGroups`, `apparel.layers`, 관련 목록)은 새 리스트로 구성한다.
- 생성 Def는 `DefDatabase<ThingDef>.Add`로 등록한다. 기존 Def의 shortHash를 복사하지 않고 생성 DefName으로 고유 shortHash를 계산한 뒤 `InitializeShortHashDictionary`를 갱신한다. 생성 후 `ApparelProperties.ResetStaticData()`와 `PawnApparelGenerator.Reset()`으로 착용/의류 후보 캐시도 다시 만든다.
- `ShortHashGiver.GiveAllShortHashes()`를 다시 호출하지 않는다. 게임 시작 시 이미 등록된 다른 모든 Def의 non-zero shortHash를 중복 할당할 수 있기 때문이다.
- RimWorld 1.7 `ThingDef`에는 `equippedStatOffsets`가 있으나 의류용 `statFactors` 목록은 없다. Stat Factor는 `ApparelStatFactorsExtension`에 저장하고 `StatWorker.GetValueUnfinalized` Harmony postfix에서 착용 의류 기준으로 적용한다.
- Stat Offset은 `ThingDef.equippedStatOffsets`에 적용한다.
- 상인 태그는 `TraderKindDef.stockGenerators`의 `tradeTag`, `tradeTags*` 멤버를 반사 조회하고 기본 `BasicClothing`, `Clothing`, `Armor`를 포함한다. 실제 모든 DLC/모드 상인 구현에서의 완전성은 게임 내 검증이 필요하다.
- BodyPartGroups는 게임에 등록된 `BodyPartGroupDef` 전체를 기본 선택한다. Apparel Tags 기본값은 LillyDress `Apparel_Base.xml`의 Royal 계열 목록이다.
- 생성된 Def는 시작 시 한 번 등록한다. 설정 변경은 다음 게임 시작부터 적용한다. 실행 중 등록된 Def를 제거/덮어쓰기하지 않는다.
- UI Stat Factor/Offset 슬라이더는 안전한 범용 범위가 확인되지 않아 초기 버전에는 숫자 입력만 제공한다.

## 미검증 항목 및 후속 작업

- 이 초기 패키지는 코드 작성 상태다. 현재 작업 환경에는 .NET SDK와 RimWorld 1.7 참조 DLL이 없어 컴파일 또는 게임 실행 테스트를 수행하지 못했다.
- Def 생성 시점, 사용자 모드의 추가 필드/DefModExtension 호환성, shortHash 초기화 및 UI 레이아웃은 실제 게임에서 확인해야 한다.
- 1.7 빌드 오류가 나면 `RimWorldModBase README.MD`를 다시 읽고 API가 실제 1.7 참조 DLL에 존재하는지 확인한 뒤 수정한다. 존재하지 않는 API를 추정해 유지하지 않는다.
- 설정은 게임 전역 ModSettings 저장을 사용한다. 세이브별 옵션으로 변경하지 않는다.

## 참조

- [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)
- [LillyDress Apparel_Base.xml](https://github.com/RimWorldLilly/LillyDress/blob/main/Defs/Apparel/Apparel_Base.xml)
- [RimWorldLib Assembly-CSharp source](https://github.com/RimWorldLilly/RimWorldLib/tree/main/Assembly-CSharp)
