# Lilly Apparel Stat Cloner

RimWorld 1.7 모드. 선택한 기존 의류 Def를 복제하고 공통 Stat Factor/Offset, Apparel Tags, Trade Tags, Covered Body Parts 및 제작 비용을 적용합니다.

## 설정 사용법

1. 모드를 활성화하고 게임을 실행합니다.
2. 옵션의 모드 설정에서 **의류 스탯 복제**를 선택합니다.
3. 전체 화면 창 왼쪽에서 복제할 의류를 선택합니다. 타일/클릭 영역은 64×64 px이며 이름은 툴팁으로 확인할 수 있습니다.
4. 검색으로 의류를 필터링하고 검색 결과 전체 선택 또는 전체 해제를 사용합니다.
5. 오른쪽에서 선택 의류에 공통 적용할 스탯 및 태그를 설정합니다.
6. 창을 닫아 설정을 저장한 뒤 게임을 재시작합니다. 복제 Def는 다음 시작 시 등록됩니다.

## 제작 비용

기본은 Cloth × 1이며 원본 `costList` 상속으로 변경할 수 있습니다.

## 빌드

모드 루트에서 `Build.bat`을 실행합니다. .NET SDK 10, RimWorld 1.7 게임 루트 DLL 및 Harmony 3.0 참조가 필요합니다. 경로 및 빌드 규칙은 [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 따릅니다.

## 주의

현재 패키지는 초기 구현 초안이며, 이 작업 환경에 게임 DLL과 .NET SDK가 없어 컴파일/인게임 테스트가 완료되지 않았습니다. 실제 사용 전 Build.bat과 게임 로그로 검증해야 합니다.
