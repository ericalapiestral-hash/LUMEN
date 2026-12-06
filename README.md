# LUMEN 6.2.0 — Color Studio

가벼운 Windows SDR 화면 보정 프로그램. LUMEN.exe 단독 실행.

## 6.2.0 Premium Color Studio

6개 프리셋을 바로 선택하는 타일, 활성 프리셋 강조, 개별 수치 직접 입력 및 초기화 버튼, 캐시된 톤 미리보기, 차콜/라벤더 디자인, 정확한 전역 단축키 안내를 적용했습니다. Figma 편집 가능한 화면: https://www.figma.com/design/Fo4Edyb98RK7yf7bleisVg?node-id=3-14 (디자인 참고용; 실제 렌더링 및 글꼴은 Windows에서 다를 수 있습니다). 기존 화면 보정/프로필/오버레이/업데이트를 유지합니다.

## 6.1.0 UI 재설계

상단 탭, 상태 바, 톤 커브와 계산된 톤 미리보기, 한 줄 슬라이더/값/더블클릭 초기화, 카테고리별 설정을 적용했습니다. 넓은 화면에서는 고정된 두 열, 좁은 화면에서는 세로 배치입니다. 차콜·라벤더 테마로 변경했으며 기존 감마 엔진과 자동 업데이트는 유지합니다. 미리보기는 계산 결과이며 실제 게임 화면 캡처가 아닙니다.

## 기능

- 밝기, 감마, 명암, 암부, 하이라이트, 색온도, RGB 보정
- 게임별 필터 추천/프로필, 모니터 선택, 원본 비교 및 복원
- 게임 포커스를 빼앗지 않는 외부 오버레이와 하단 Quick OSD
- GitHub 자동 업데이트 및 기존 업데이트 복구 기능
- 화면 필터와 게임/설정 두 메뉴. 시작 시 화면 필터 표시.

6.0에서는 CPU/GPU 성능 최적화, ADLX 드라이버 제어, PresentMon, FPS/핑 측정, 시스템 모니터, 파일 정리, 시작 프로그램 관리 및 관련 런타임을 제거했습니다. 별도 다운로드나 추가 실행 파일이 필요하지 않습니다. Windows GDI 감마 램프 방식은 SDR 모니터 전체에 적용되며, HDR 및 독점 전체화면/일부 드라이버에서는 보정 또는 외부 오버레이가 제한될 수 있습니다. 독립 채도/선명도 기능이나 게임 삽입은 제공하지 않습니다.

## 기존 5.x에서 업데이트할 경우

기존 화면 필터 및 게임 프로필은 같은 설정 파일에서 불러옵니다. 이전 Windows/GPU 최적화, 시작 프로그램 등록 해제 및 격리 파일은 **자동으로 복구하거나 삭제하지 않습니다**. 기존 %LOCALAPPDATA%\LUMEN의 boost-recovery.xml, gpu-recovery.xml, power-recovery.txt, quarantine 및 HKCU\Software\LUMEN\StartupBackup은 그대로 보존합니다.

이전 변경을 원상복구하려면 업데이트 전에 v5.6.0에서 자동 게임 부스트를 해제하고 복구 센터(전원, 원클릭, GPU)와 시작 프로그램 관리에서 필요한 항목을 복원하세요. 이미 업데이트했다면 6.0을 트레이에서 완전히 종료한 후 [공식 v5.6.0](https://github.com/ericalapiestral-hash/LUMEN/releases/tag/v5.6.0)을 별도로 실행하여 자동 업데이트/자동 부스트를 끄고 복구한 뒤 6.0을 다시 실행하세요. 두 버전을 동시에 실행하지 마세요. 복구 기록이 없거나 외부에서 변경된 설정은 자동 복구할 수 없을 수 있습니다.

## 단축키

- Alt+Z 또는 Ctrl+Alt+F6: 오버레이
- Ctrl+Alt+F9: 보정 전환
- Ctrl+Alt+F10: 원본 복원
- Ctrl+Alt+F8: 원본 비교
- Ctrl+Alt+F7: 다음 프리셋
- Ctrl+Alt+F11: 패널 숨기기
- Ctrl+Alt+위/아래: 밝기, 좌/우: 암부, PgUp/PgDn: 감마
- Ctrl+Alt+Home: 항목 선택, Insert/Delete: 증가/감소, End: 선택 항목 초기화

## 빌드 및 검증

Build_LUMEN.cmd로 Windows .NET Framework C# 컴파일러를 사용합니다. CI에서 외부 엔진 없는 실행 파일, 감마 계산, UI 배치, 오버레이 및 업데이트/롤백을 검사합니다. 실제 GPU/모니터별 동작은 별도 검증이 필요합니다.

[이전 5.6.0 소스 및 기능 기록](https://github.com/ericalapiestral-hash/LUMEN/tree/v5.6.0)
