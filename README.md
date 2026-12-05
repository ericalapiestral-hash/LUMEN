# LUMEN 4.3.1 — Game Color Studio

Windows 10/11, .NET Framework 4.8. SDR display gamma control, not GPU frame injection. Source build; run Start_LUMEN.cmd in a writable folder. Existing v2 profiles remain in %LOCALAPPDATA%\LUMEN\settings-v2.xml. Exit older versions via tray before launching.

## 4.3.1 업데이트 경로 복구

현재 프로세스의 실행 경로, Windows Forms 경로 및 실행 어셈블리 경로를 확인합니다. 다운로드는 실행 위치와 무관하게 `%LOCALAPPDATA%\LUMEN\updates`에 저장합니다. 기존 파일이 이동·삭제되었거나 경로에 쓰기 권한이 없으면 `%LOCALAPPDATA%\LUMEN\app\LUMEN.exe`에 안전하게 새로 설치하고 실행합니다. 기존 복사본이 있으면 별도의 복구 폴더를 사용합니다. 다른 폴더에 있는 무관한 실행 파일을 무작위로 검색하거나 덮어쓰지 않습니다. 기존 설정은 유지합니다. Windows CI는 일반 교체, 롤백, 기존 실행 파일 없이 새 위치에 설치하는 경우를 검사합니다.

## 4.3.0 게임 오버레이

- Alt+Z / Ctrl+Alt+F6: 별도 최상위 패널을 포커스 변경 없이 표시/숨김. 게임 밖으로 전환하면 패널만 닫고 기존 필터 유지 설정을 따릅니다.
- WS_EX_NOACTIVATE, ShowWithoutActivation, MA_NOACTIVATE를 사용하며 게임 프로세스에 DLL을 삽입하지 않습니다. 게임이 마우스를 잠그는 경우 Ctrl+Alt+Home으로 항목 선택, Ctrl+Alt+Insert/Delete로 조절, F7/F8/F9/F10(+Ctrl+Alt)로 프리셋/비교/전환/복원합니다.
- Windows 전체화면 최적화/무테 환경에서는 외부 패널을 표시할 수 있으나 실제 독점 전체화면에서는 표시가 보장되지 않습니다. 게임의 전체화면 설정을 강제로 변경하지 않습니다.
- CI에서 실제 패널 표시 및 비활성화 스타일/마우스 메시지 응답을 확인합니다. 실제 게임 화면/안티치트 호환성은 별도 검증이 필요합니다.

## 4.2.0 업데이트 시스템

Connector 방식의 PowerShell 도우미를 사용합니다. API/매니페스트 fallback, SHA-256과 크기 및 버전 검증, 다운로드 재시도·취소, 도우미 준비 확인, 이전 프로세스 종료 대기, 새 프로세스 시작 신호, 실패 시 롤백, 성공 시 백업 제거, 로그를 지원합니다. 파일 이름이 바뀌어도 현재 프로세스 경로를 사용합니다. 이전 버전의 업데이트 도우미가 실패하면 최신 EXE를 한 번 직접 내려받아 실행하세요. 로그: `%LOCALAPPDATA%\LUMEN\update.log`. Windows CI는 실제 EXE 교체와 실패 복원을 검사합니다.

## 4.1.1 Alt+Tab 개선

- 게임 창을 벗어나도 등록 게임이 열려 있으면 보정을 유지하는 옵션을 기본 활성화합니다. 이 옵션은 게임 외의 해당 모니터 화면에도 영향을 줍니다. 게임 종료 시 게임 전용 모드에서는 원본으로 복원합니다.
- 포커스/디스플레이 변경 이후 감마를 재적용하며, 불일치 시 최대 세 차례까지 재시도합니다. 동일한 게임 창으로 복귀할 때 프로필을 다시 불러오지 않습니다. F10 및 원본 비교는 항상 복원을 우선합니다.
- 실제 게임 화면에서의 적용 여부는 드라이버와 HDR에 따라 달라집니다.

## 4.1 변경 사항

- 사이드바, 실시간 상태, 사용자 지정 슬라이더, 실행 중인 창 선택, 진단 정보 복사.
- 새 설정의 기본 적용 범위는 전체 디스플레이입니다. 이전 사용자 설정은 유지합니다.
- 감마 읽기값 확인, 불일치 시 한 번 재적용. 읽기값 일치는 실제 게임 화면에 반영됨을 보장하지 않습니다.
- AMD ADLX 직접 제어와 독점 전체화면 오버레이 및 HDR은 미지원입니다.

## 전체화면

게임 설정을 전체화면으로 유지하고 Windows 전체화면 최적화를 사용하면 Alt+Z 패널이 표시될 수 있습니다. 독점 전체화면에서 일반 외부 패널이 보인다고 보장하지 않습니다. 아래 단축키는 패널 없이 작동하도록 구현했습니다. 게임/드라이버/HDR/단축키 충돌에 따라 색 보정이나 키 동작이 제한될 수 있습니다. 게임 등록 및 SDR/HDR 끄기를 확인하세요.

- Alt+Z / Ctrl+Alt+F6: 외부 패널
- Ctrl+Alt+Up / Down: 밝기 +3 / -3
- Ctrl+Alt+Right / Left: 암부 +5 / -5
- Ctrl+Alt+PageUp / PageDown: 감마 +0.05 / -0.05
- Ctrl+Alt+F7: 다음 프리셋, F8: 원본 비교, F9: 필터 전환, F10: 원본 복원 (모두 Ctrl+Alt 포함)
- 방향키/감마 조절은 등록된 게임(또는 자동 제한을 끈 상태)에서만 적용하며 꺼져 있으면 보정을 켭니다.

- Ctrl+Alt+Home: 조절할 색상 항목 순환 (밝기, 감마, 명암, 암부, 하이라이트, 색온도, RGB)
- Ctrl+Alt+Insert / Delete: 선택 항목 증가 / 감소
- Ctrl+Alt+End: 선택 항목 기본값으로 초기화
- 설정 탭에서 Windows 알림을 켜면 단축키 조절값 알림이 표시됩니다. 독점 전체화면이나 알림 집중 모드에서는 알림이 보이지 않을 수 있습니다.
- 설정 탭의 프로필 전체 백업 / 복원으로 XML 파일을 내보내고 가져올 수 있습니다. 가져오기 전 기존 설정은 settings-v2.xml.previous로 보존합니다.

### 선택 사항: 실제 렌더링 내부 필터

optional-reshade/LUMEN.fx는 공식 ReShade(https://reshade.me/)를 이미 지원하고 허용하는 오프라인 싱글 플레이 게임에 한해서 사용하는 별도 SDR 셰이더입니다. 설치된 ReShade의 효과 검색 경로(보통 reshade-shaders/Shaders)에 LUMEN.fx를 복사하고 게임 실행 후 Home 메뉴에서 Reload, LUMEN Color Studio를 켭니다. 채도, 색조, 생동감, 노출, 선명도 등도 조절할 수 있습니다. 데스크톱 LUMEN과 설정은 공유하지 않습니다. 이중 보정 방지를 위해 데스크톱 보정은 끄세요. 온라인 게임/안티치트 보호 게임(PUBG, 원신 포함)에는 설치하지 마세요. ReShade 자체는 포함하거나 자동 설치하지 않습니다. 실제 셰이더 컴파일 및 렌더링 테스트는 아직 수행하지 않았습니다.

## GitHub 배포

예정 저장소: ericalapiestral-hash/LUMEN (공개). 기존 다른 저장소에 덮어쓰지 않습니다. Git for Windows와 GitHub CLI를 설치하고 `gh auth login`을 수행한 뒤 Publish_GitHub.cmd를 실행합니다. 공개 여부 확인 후 새 저장소(또는 비어 있는 공개 저장소)에 소스와 v4.1.1 태그를 푸시합니다. 기존 커밋이 있는 저장소에는 덮어쓰지 않습니다. 워크플로 권한/정책 문제나 빌드 실패가 있으면 Actions 로그를 확인하세요. 초기 커밋에는 git 사용자 이름과 이메일 설정이 필요할 수 있습니다. 공개 저장소를 만들기 원하지 않으면 실행하지 마세요. 비공개 릴리스 업데이트는 현재 미지원입니다.

### GitHub 웹 업로드 (CLI 없이)

1. https://github.com/new 에서 이름이 LUMEN인 공개 저장소를 만듭니다. 초기 README를 생성하지 않아도 됩니다.
2. 압축 안 LUMEN 폴더의 **내용물**을 저장소 루트에 업로드합니다. `.github/workflows/release.yml`와 `.gitignore`도 반드시 포함하세요. 업로드에서 누락되면 GitHub의 Add file > Create new file로 해당 경로에 파일을 생성하고 원본 내용을 붙여 넣습니다.
3. Actions > Build and release LUMEN > Run workflow > main 선택 > publish 체크 > Run workflow. Windows에서 컴파일과 자체 테스트가 성공하면 현재 버전에 맞는 릴리스가 생성됩니다.
4. Releases에서 LUMEN-Windows.zip 또는 LUMEN.exe를 받습니다. 실행 중인 이전 버전은 완전히 종료한 뒤 사용합니다.

### 후속 릴리스

이후 새 버전은 Lumen.cs 표시 버전 및 Updater.cs의 AssemblyVersion, AssemblyFileVersion, Current와 User-Agent, SelfTest.cs의 기대 버전을 함께 변경하고 커밋/푸시한 뒤 `git tag vX.Y.Z`와 `git push origin vX.Y.Z`로 릴리스합니다. Actions가 Windows에서 빌드하고 자체 테스트를 실행한 후 LUMEN.exe, ZIP 및 SHA256SUMS.txt를 게시합니다. main에 푸시할 때는 빌드와 테스트만 수행합니다. 태그 푸시 또는 수동 publish 실행 시에만 릴리스를 게시합니다. Actions 성공 여부와 Releases 파일을 반드시 확인합니다.

## 업데이트

시작 시 비동기로 GitHub 공개 latest release를 확인합니다(설정에서 끌 수 있습니다). 게임이 활성화되어 있으면 자동 알림을 미루고 프로그램 설정창을 다시 열었을 때 안내합니다. 새 버전이 발견되면 확인을 받고 다운로드합니다. 설정/트레이의 업데이트 확인 버튼도 사용 가능합니다. SHA-256 digest, 파일 크기, 버전을 검사한 뒤 기존 색상 복원과 설정 저장 후 앱을 종료합니다. 별도 실행 파일이 기존 프로세스 종료를 기다린 뒤 실행 파일을 교체하고 재시작합니다. 기존 exe는 .bak으로 남습니다. 정상 업데이트 후 임시 설치 도우미를 삭제하도록 구현했습니다. 비정상 종료 시 임시 파일이 남을 수 있습니다. SHA-256은 다운로드 무결성 확인이며 코드 서명을 대체하지 않습니다. 계정이나 저장소가 침해되면 위험할 수 있습니다. 업데이트 실패 시 기존 exe 및 .bak을 확인하세요. 소스에서 다시 컴파일하면 이전 버전으로 돌아갈 수 있으니 업데이트 후 Start_LUMEN.cmd만 실행하세요. 셰이더/README는 자동 갱신되지 않습니다.

Windows 컴파일, 실제 RX 5700 XT 및 독점 전체화면, GitHub 릴리스 게시와 업데이트 설치는 이 환경에서 검증하지 못했습니다. 외부 패널은 게임 포커스를 이동할 수 있습니다. 강제 게임 후킹, 안티치트 우회, 관리자 권한 상승은 제공하지 않습니다.

## 검증 범위

4.1.1은 소스 배포용입니다. GitHub Actions의 `--self-test`는 버전, 프리셋 직렬화, 기본 보정값, 보정 곡선 범위 및 단조성을 점검합니다. 실제 모니터 출력과 게임 호환성 검증은 Windows에서 별도로 해야 합니다. ADLX 직접 연동, HDR 및 온라인 게임 독점 전체화면용 렌더링 오버레이는 미구현입니다.
