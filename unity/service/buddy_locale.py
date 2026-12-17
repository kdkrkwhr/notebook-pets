"""Presentation for one Unity request. Save files, IDs and player-authored text stay in their original form."""
from contextlib import contextmanager
from contextvars import ContextVar
from functools import lru_cache
import re


_language = ContextVar('buddy_language', default='ko')


@contextmanager
def request_language(req):
    selected = 'en' if isinstance(req, dict) and req.get('language') == 'en' else 'ko'
    token = _language.set(selected)
    try:
        yield
    finally:
        _language.reset(token)


def language():
    return _language.get()


# Persist codes with the spec so a language switch never requires a fresh AI call.
SPEC_MESSAGES = {
    'git': ('Codex를 사용하려면 Git 설치 상태를 확인해 주세요.', 'Install Git to use Codex for project work.'),
    'workspace': ('기존 프로젝트 폴더의 전체 경로를 입력해 주세요.', 'Enter the absolute path to an existing project folder.'),
    'save_folder': ('지시서를 저장할 폴더의 전체 경로를 확인해 주세요.', 'Check the absolute path to your spec folder.'),
    'unsafe': ('바로 가기, 연결된 폴더, 공책 또는 보호된 경로는 사용할 수 없어요.', 'Links, redirected folders, notebooks and protected paths are not allowed.'),
    'changed': ('프로젝트, 파일, AI 또는 지시서가 바뀌었어요. 다시 작성한 뒤 확인해 주세요.', 'The project, files, AI or spec changed. Draft and review a fresh spec.'),
    'saved_file': ('저장한 파일이 이동되거나 변경되었어요.', 'The saved spec has moved or changed.'),
    'write': ('저장 폴더의 권한과 여유 공간을 확인해 주세요. 기존 파일은 유지했어요.', 'Check folder permissions and free space. Existing files were preserved.'),
    'no_ai': ('설정에서 Claude Code 또는 Codex를 선택해 주세요.', 'Choose Claude Code or Codex in Settings.'),
    'message': ('개발 업무를 1~4000자로 적어 주세요.', 'Describe the task in 1 to 4000 characters.'),
    'failed': ('지시서 작성에 실패했어요. 자동으로 재시도하지 않았어요.', 'Drafting failed. No automatic retry was made.'),
    'interrupted': ('이미 시작한 작업이에요. 결과가 확인될 때까지 다시 실행하지 않아요.', 'This request has already started. It will not be repeated.'),
    'id': ('다른 작업에 사용한 요청 번호예요.', 'That request ID belongs to a different task.'),
    'structure': ('제목과 목표, 대상 파일, 단계, 검증을 모두 채워 주세요.', 'Include a title, objective, files, steps and verification.'),
    'files': ('수정 파일과 새 파일을 구분하고 경로를 확인해 주세요.', 'Check project paths and distinguish edits from new files.'),
    'symbol': ('참조한 이름을 소스에서 확인할 수 없어요.', 'A referenced symbol was not found in the source.'),
    'reference': ('프로젝트에서 확인할 수 없는 파일을 가리키고 있어요.', 'A file reference could not be verified in the project.'),
    'verification': ('확인된 검사 명령 하나와 완료 조건을 적어 주세요.', 'Include one known check command and a concrete acceptance criterion.'),
    'placeholder': ('미완성 표시나 모호한 지시가 남아 있어요.', 'Resolve placeholders or vague instructions.'),
    'size': ('지시서가 비어 있거나 너무 길거나 읽을 수 없는 문자가 있어요.', 'The spec is empty, too long or contains invisible characters.'),
    'source': ('읽을 수 있는 프로젝트 소스 파일을 찾지 못했어요.', 'No readable project source files were found.'),
    'approval': ('실행 확인이 만료되었거나 일치하지 않아요. 다시 검토해 주세요.', 'Approval expired or did not match. Review the spec again.'),
    'review': ('검증 경고를 해결한 지시서만 실행할 수 있어요.', 'Resolve verification warnings before running this spec.'),
    'repository': ('Git 프로젝트의 최상위 폴더를 선택해 주세요.', 'Select the root folder of a Git project.'),
    'configuration': ('프로젝트 안에 CLI 실행 설정이 있어요. 안전을 위해 저장만 할 수 있어요.', 'Project CLI configuration was found. Only saving is available.'),
    'cli': ('선택한 CLI의 설치 경로와 로그인 상태를 확인해 주세요.', 'Check the selected CLI installation and sign-in.'),
    'timeout': ('CLI 응답 시간이 지났어요. 다시 실행하지 않았어요.', 'The CLI timed out. It was not run again.'),
    'execution': ('CLI 작업을 완료하지 못했어요. 자동으로 재실행하지 않아요.', 'The CLI failed to finish. It will not be run again automatically.'),
    'edits': ('제안이 승인 범위에 맞지 않거나 적용할 변경이 없어요.', 'The proposal was outside the approved scope or contained no applicable changes.'),
    'check': ('검사가 실패했거나 끝나지 않아 변경을 적용하지 않았어요.', 'Checks failed or did not finish. No changes were applied.'),
    'check_missing': ('격리 검사 환경을 준비할 수 없어 변경을 적용하지 않았어요.', 'The isolated check could not start. No changes were applied.'),
    'check_timeout': ('검사 시간이 지나 변경을 적용하지 않았어요.', 'The check timed out. No changes were applied.'),
    'apply': ('파일 변경을 완료하지 못했어요. 프로젝트의 변경 내역을 확인해 주세요.', 'Could not finish applying changes. Inspect your project diff.'),
    'scope': ('대상 소스가 너무 많아요. 범위를 줄여 다시 작성해 주세요.', 'Too much source was selected. Draft a smaller task.'),
    'sensitive': ('비밀값으로 보이는 내용이 있어 중단했어요. 민감한 정보를 빼고 요청해 주세요.', 'Potential secret detected. Remove sensitive values before continuing.'),
    'incomplete_tests': ('격리된 복사본에 발견한 테스트를 모두 담을 수 없어 실행을 보류했어요.', 'Some discovered tests could not be included in the isolated snapshot.'),
}


def spec_text(key):
    return SPEC_MESSAGES[key][language() == 'en']


# Only authored labels, diagnostics and offline action receipts are eligible for lookup.
ENGLISH = {
    "주민 호감도를 올려 이 도안을 해금해 주세요.": "Earn friendship with this resident to unlock the blueprint.",
    "진화 방향을 준비했어요.": "Your evolution paths are ready.",
    "원본 그림을 활성 AI로 다시 그린 뒤 탄생을 확정해 주세요.": "Redraw the original with your active AI before confirming birth.",
    "임시 분석 저장본의 원본 그림이 다릅니다.": "The pending design belongs to a different drawing.",
    "16MB 이하의 이미지 파일을 골라 주세요.": "Choose an image no larger than 16 MB.",
    "한 변이 4096픽셀 이하인 정지 이미지를 골라 주세요.": "Choose a still image no larger than 4096 pixels on either side.",
    "PNG, JPG 또는 WebP 이미지 파일을 확인해 주세요.": "Choose a readable PNG, JPG or WebP image.",
    "그림은 4MB 이하의 PNG여야 합니다.": "Use a PNG drawing no larger than 4 MB.",
    "도화지에 먼저 버디를 그려 주세요.": "Draw your buddy on the canvas first.",
    "그림을 읽을 수 없습니다. 2048픽셀 이하의 PNG를 사용해 주세요.": "The drawing could not be read. Use a PNG no larger than 2048 pixels on either side.",
    "이름은 제어 문자 없이 1~80자로 입력해 주세요.": "Enter a name between 1 and 80 characters, without control characters.",
    "등록된 종족과 속성을 선택해 주세요.": "Choose a species and an element from the list.",
    "3D 형태의 이동 방식이 올바르지 않습니다.": "The 3D model has an invalid gait.",
    "3D 형태의 부품 개수가 올바르지 않습니다.": "The 3D model has an invalid number of parts.",
    "3D 부품의 관절이나 색상이 올바르지 않습니다.": "A 3D part has an invalid joint or color.",
    "3D 선 부품의 좌표가 올바르지 않습니다.": "A 3D stroke has invalid coordinates.",
    "3D 입체 부품의 모양이나 크기가 올바르지 않습니다.": "A 3D part has an invalid shape or size.",
    "AI의 3D 분석 응답 크기가 올바르지 않습니다.": "The 3D analysis response has an invalid size.",
    "AI가 사용할 수 있는 3D 분석을 반환하지 못했습니다. 자동 재요청은 하지 않았습니다.": "The AI returned an unusable 3D model. No automatic retry was made.",
    "AI 연결 설정을 확인해 주세요.": "Check your AI connection settings.",
    "설치된 CLI의 전체 파일 경로를 입력하거나 자동 탐색을 위해 비워 주세요.": "Enter the full path to the installed CLI, or leave it blank to find it automatically.",
    "모델 ID에는 영문, 숫자, 마침표, 콜론, 밑줄, 하이픈을 사용할 수 있어요.": "Use letters, numbers, periods, colons, underscores or hyphens in the model ID.",
    "이 저장 파일은 다른 버전에서 만들어졌습니다.": "This save was created with a different version.",
    "다른 형식의 저장 파일입니다. 원본을 유지했습니다.": "This file uses a different save format. The original has been kept.",
    "저장된 그림 또는 3D 형태의 무결성을 확인할 수 없습니다.": "The saved drawing or 3D model failed its integrity check.",
    "저장된 3D 형태를 읽을 수 없습니다.": "The saved 3D model could not be read.",
    "진화 기록의 속성을 확인할 수 없습니다.": "The element in the evolution record could not be verified.",
    "저장된 버디의 탄생 기록을 확인할 수 없습니다.": "Your buddy’s birth record could not be verified.",
    "아지트 구역을 확인해 주세요.": "Choose a valid hideout area.",
    "아지트 좌표가 범위를 벗어났습니다.": "That position is outside the hideout.",
    "임시 분석 저장본의 크기를 확인할 수 없습니다.": "The temporary analysis file has an invalid size.",
    "임시 분석 저장본의 ID를 확인할 수 없습니다.": "The temporary analysis file has an invalid ID.",
    "임시 분석 저장본이 손상되었습니다.": "The temporary analysis file is damaged.",
    "활성 AI 설정을 확인해 주세요.": "Check the settings for your active AI provider.",
    "이미 탄생한 버디가 있습니다.": "This notebook already has a buddy.",
    "이미 다른 선택으로 탄생한 버디입니다.": "This buddy was already created with different choices.",
    "버디를 저장할 수 없습니다.": "Your buddy could not be saved.",
    "현재 버디와 요청의 그림이 다릅니다. 저장된 버디를 다시 열어 주세요.": "This drawing belongs to a different buddy. Reopen your saved buddy.",
    "버디의 탄생을 먼저 확정해 주세요.": "Confirm your buddy’s birth first.",
    "공책 백업 정리 기록을 확인할 수 없습니다.": "The notebook backup rotation record could not be verified.",
    "초기화를 요청한 공책과 현재 기록이 다릅니다. 저장 상태를 다시 확인해 주세요.": "The notebook changed before the reset. Check the current save.",
    "백업 파일의 무결성을 확인하지 못했습니다. 초기화를 중단했습니다.": "The backup failed its integrity check. The reset was stopped.",
    "공책 백업을 저장할 수 없습니다. 열어 둔 백업 파일을 닫고 저장 폴더의 여유 공간과 쓰기 권한을 확인해 주세요.": "The notebook backup could not be saved. Close any open backup files and check the save folder’s free space and write permissions.",
    "새 공책이 열려 있습니다. 저장 상태를 다시 확인해 주세요.": "A new notebook is open. Check the current save.",
    "돌봄이나 대화를 할 버디의 탄생 기록을 다시 열어 주세요.": "Reopen your buddy’s notebook before starting care or chat.",
    "실험 공책 요청 번호를 확인해 주세요.": "The lab notebook request ID is invalid.",
    "다른 실험 공책에서 사용한 요청 번호예요.": "Another lab notebook already used this request ID.",
    "실험 공책이 바뀌었어요. 현재 상태를 다시 확인해 주세요.": "The lab notebook changed. Check its current state.",
    "실험 공책의 성장을 처음부터 시작했어요.": "Growth has restarted in the lab notebook.",
    "이 게임 기록은 더 새로운 버전에서 저장했습니다.": "This game was saved with a newer version.",
    "이 가구 배치 기록은 더 새로운 버전에서 저장했습니다.": "This furniture layout was saved with a newer version.",
    "저장된 그림이나 3D 도안의 무결성을 확인할 수 없습니다.": "The saved drawing or 3D design failed its integrity check.",
    "실험용 공책에서만 사용할 수 있어요.": "This action is available only in the lab notebook.",
    "실험 모드에서 실험용 공책을 열어 주세요.": "Open the lab notebook in lab mode.",
    "알 수 없는 게임 요청입니다.": "Unknown game request.",
    "게임 요청이 너무 큽니다.": "The game request is too large.",
    "다른 게임 요청을 처리 중입니다.": "Another game request is in progress.",
    "게임 저장소를 열거나 기록할 수 없습니다.": "The game save could not be opened or written.",
    "그림 또는 게임 요청 형식을 확인해 주세요.": "Check the format of the drawing or game request.",
    "그림 분석 또는 저장 기록을 확인할 수 없습니다. 원본은 보존됩니다.": "The drawing analysis or save could not be verified. The original has been kept.",
    "요청을 완료하지 못했습니다. 원본 저장을 보존했습니다.": "The request could not be completed. The original save has been kept.",
    "다른 공책 요청이 끝난 뒤 다시 열어 주세요.": "Wait for the other notebook request to finish, then reopen the notebook.",
    "공책의 필수 테이블을 확인할 수 없습니다.": "The notebook is missing required tables.",
    "공책의 저장 항목을 확인할 수 없습니다.": "The notebook’s saved entries could not be verified.",
    "공책 데이터의 무결성을 확인할 수 없습니다.": "The notebook failed its integrity check.",
    "공책에 저장된 그림 또는 게임 기록을 읽을 수 없습니다.": "The saved drawing or game record could not be read.",
    "공책 파일이 비어 있거나 사라졌습니다.": "The notebook file is empty or missing.",
    "공책 번호를 확인할 수 없습니다.": "The notebook ID could not be verified.",
    "복구할 수 있는 자동 백업이 없습니다. 공책 원본을 보존했습니다.": "No automatic backup is available for recovery. The original notebook has been kept.",
    "복구할 백업을 복사하지 못했습니다.": "The recovery backup could not be copied.",
    "현재 공책에 사용할 수 있는 정상 백업이 없습니다. 공책 원본을 보존했습니다.": "No valid backup exists for this notebook. The original has been kept.",
    "공책을 다시 열어 자동 복구를 진행해 주세요.": "Reopen the notebook to start automatic recovery.",
    "공책은 저장했지만 자동 백업을 갱신하지 못했어요. 저장 공간과 파일 권한을 확인한 뒤 공책을 다시 열어 주세요.": "The notebook was saved, but its automatic backup could not be updated. Check free space and file permissions, then reopen the notebook.",
    "전용 실험 공책 경로를 확인해 주세요.": "Check the path to the lab notebook.",
    "실험용 저장 파일의 경로를 확인해 주세요.": "Check the path to the lab save file.",
    "먼저 실험용 공책을 열어 주세요.": "Open the lab notebook first.",
    "실험용 공책은 실험 모드에서 열어 주세요.": "Open lab notebooks in lab mode.",
    "요청한 공책과 저장 프로필이 다릅니다.": "The requested notebook and save profile do not match.",
    "실험용 공책의 원본 경로를 확인해 주세요.": "Check the lab notebook’s source path.",
    "원본 공책의 절대 경로를 확인해 주세요.": "Enter the absolute path to the original notebook.",
    "일반 공책을 원본으로 선택해 주세요.": "Choose a regular notebook as the source.",
    "원본 공책의 저장 형식을 확인해 주세요.": "Check the original notebook’s save format.",
    "저장이 끝난 대화에서 문장을 선택해 주세요.": "Choose a line from a saved conversation.",
    "원문이 비어 있거나 3,000자를 넘어 저장할 수 없어요.": "A saved line must contain between 1 and 3,000 characters.",
    "대사는 20개까지 보관해요. 먼저 다른 대사의 보관을 해제해 주세요.": "You can keep up to 20 lines. Remove a saved line first.",
    "보관한 대사의 용량이 가득 찼어요. 먼저 다른 대사의 보관을 해제해 주세요.": "Your saved lines are full. Remove a saved line first.",
    "기억 노트의 동작을 확인해 주세요.": "Choose a valid memory notebook action.",
    "기억할 대사의 화자와 대화 번호를 확인해 주세요.": "Check the speaker and conversation ID of the line you want to save.",
    "설정한 CLI 실행 파일을 찾을 수 없어요.": "The configured CLI executable could not be found.",
    "최신 Claude Code로 업데이트해 주세요.": "Update Claude Code to the latest version.",
    "Claude Code에 Claude 계정으로 로그인해 주세요.": "Sign in to Claude Code with your Claude account.",
    "최신 Codex CLI로 업데이트해 주세요.": "Update the Codex CLI to the latest version.",
    "codex login 명령으로 ChatGPT 계정에 로그인해 주세요.": "Run codex login to sign in with your ChatGPT account.",
    "사용할 CLI를 선택해 주세요.": "Choose a CLI provider.",
    "CLI 설치 경로와 로그인 상태를 확인해 주세요.": "Check the CLI installation path and sign-in status.",
    "대화에 사용할 수 없는 문자가 있어요.": "The message contains an unsupported character.",
    "돌봄 또는 대화 요청 번호를 확인해 주세요.": "Check the care or chat request ID.",
    "지원하지 않는 돌봄 행동이에요.": "Choose a supported care action.",
    "이미 다른 내용으로 사용한 요청 번호예요.": "This request ID has already been used for a different action.",
    "이 대화는 이미 전송을 시작했지만 저장된 답변이 없어요. 다시 보내면 새 AI 요청을 사용해요.": "This chat request was sent, but no reply was saved. Sending again uses a new AI request.",
    "냠냠, 맛있다! 잘 먹었어.": "Mmm, that was delicious. Thanks!",
    "와, 간식이다! 하나씩 아껴 먹고 싶어.": "A treat! I want to make every bite last.",
    "너랑 노니까 신난다!": "I love playing with you!",
    "하암… 졸려. 잘 자, 내일 만나!": "Yawn… I’m sleepy. Good night! See you tomorrow.",
    "손이 따뜻해. 조금만 더 쓰다듬어 줘.": "Your hand is so warm. Stay a little longer?",
    "지원하지 않는 모험 행동이에요.": "Choose a supported adventure action.",
    "선택한 모험 정보를 확인해 주세요.": "Check your adventure selection.",
    "성장 단계를 확인해 주세요.": "Check the growth stage.",
    "모험 요청 번호를 확인해 주세요.": "Check the adventure request ID.",
    "게임 날짜가 바뀌었어요. 오늘 일과를 다시 확인해 주세요.": "A new game day has started. Check today’s routine.",
    "성장 단계가 바뀌었어요. 다시 확인해 주세요.": "Your buddy’s growth stage changed. Check the current stage.",
    "현재 단계에서 준비할 다음 진화가 없어요.": "There is no next evolution to prepare at this stage.",
    "실험 공책에서 다음 진화 조건을 채웠어요.": "The lab buddy is ready for its next evolution.",
    "던전 이름을 확인해 주세요.": "Choose a valid dungeon.",
    "이미 마친 산책 선택이에요.": "You already made this walk choice.",
    "던전 진행 상태가 바뀌었어요. 현재 방을 확인해 주세요.": "Your dungeon progress changed. Check the current room.",
    "던전 조작 기록을 확인할 수 없어요. 저장된 지점에서 다시 시작해 주세요.": "Could not verify this run. Resume from the saved checkpoint.",
    "이미 마친 던전 선택이에요.": "You already made this dungeon choice.",
    "먼저 진행 중인 산책 선택을 마쳐 주세요.": "Finish your current walk choice first.",
    "먼저 산책에서 던전을 발견해 주세요.": "Discover this dungeon on a walk first.",
    "산책 에너지가 충전 중이에요.": "Your walk energy is recharging.",
    "오늘 이미 탐험을 마친 던전이에요.": "You already cleared this dungeon today.",
    "먼저 야생 친구와의 만남을 마쳐 주세요.": "Finish your encounter with the wild buddy first.",
    "진행 중인 던전을 먼저 마쳐 주세요.": "Finish your current dungeon first.",
    "가던 길을 이어갔어요.": "You continued down the path.",
    "방에 들어왔어요. 지나갈 길을 골라 주세요.": "You entered the room. Choose a path.",
    "탐험 결과를 공책에 기록했어요.": "The expedition result was recorded in your notebook.",
    "별일 없이 느긋하게 산책했어요.": "You enjoyed a peaceful walk.",
    "산책 중 경험치를 발견했어요!": "You found XP on your walk!",
    "산책 중 몬스터를 만났어요!": "You met a wild buddy on your walk!",
    "야생 몬스터와 헤어졌어. 다시 산책할 수 있어.": "You waved goodbye. You can go for another walk.",
    "저장된 진화 방향을 불러왔어요.": "Your saved evolution paths are ready.",
    "세 가지 진화 방향을 준비했어요.": "Three evolution paths are ready.",
    "선택한 방향으로 진화했어요!": "Your buddy evolved along your chosen path!",
    "진화 정보를 확인해 주세요.": "Check your evolution selection.",
    "친구가 바뀌었어요. 다시 확인해 주세요.": "Your buddy changed. Check the current buddy.",
    "아직 진화 조건을 모두 채우지 못했어요.": "Complete every evolution requirement first.",
    "진행 중인 산책이나 탐험 선택을 먼저 마쳐 주세요.": "Finish your current walk or expedition choice first.",
    "이 진화 선택은 더 이상 유효하지 않아요.": "This evolution choice has expired.",
    "진화 방향이 이미 저장되었어요.": "Your evolution paths have already been saved.",
    "화면에 표시된 진화 방향을 골라 주세요.": "Choose one of the evolution paths on the screen.",
    "사료가 없어. 출석 보급이나 배틀 보상으로 모아.": "You’re out of food. Get more from your daily gift or battle rewards.",
    "너무 배고파서 훈련을 못 해. !밥줘 먼저.": "Your buddy is too hungry to train. Feed it first.",
    "떠날 조우가 없어.": "There’s no wild buddy to leave.",
    "야생 몬스터가 없어. !산책 으로 조우부터.": "Go on a walk to meet a wild buddy first.",
    "오늘 출석 이미 했어.": "You already collected today’s gift.",
    "오늘의 퀘스트 보상은 이미 받았어.": "You already collected today’s quest reward.",
    "아직 오늘의 목표를 다 채우지 못했어. !퀘스트로 확인해 줘.": "Finish today’s tasks before collecting the quest reward.",
    "옷장의 행동을 확인해 주세요.": "Choose a valid wardrobe action.",
    "도감에서 아이템을 확인해 주세요.": "Choose an item from the collection.",
    "지금 구매할 수 없는 아이템이에요.": "This item is unavailable for purchase.",
    "코인이 부족해요.": "You need more coins.",
    "먼저 획득해야 착용할 수 있어요.": "Collect this item before equipping it.",
    "이 도안에는 장식을 고정할 부위가 없어요.": "This design has no attachment point for the item.",
    "현재 착용 중인 아이템을 다시 확인해 주세요.": "Check which item is currently equipped.",
    "옷장 저장 기록을 확인할 수 없어요.": "The saved wardrobe could not be verified.",
    "옷장의 구매 기록을 확인할 수 없어요.": "The wardrobe purchase record could not be verified.",
    "옷장의 착용 기록을 확인할 수 없어요.": "The equipped items could not be verified.",
    "아이템의 가격을 확인할 수 없어요.": "The item’s price could not be verified.",
    "저장된 3D 도안의 무결성을 확인할 수 없어요.": "The saved 3D design failed its integrity check.",
    "이 도안에는 장식을 고정할 몸통 관절이 없어요.": "This design has no body joint for attaching this item.",
    "배치 좌표와 회전을 확인해 주세요.": "Check the placement coordinates and rotation.",
    "방이나 마당 안에 가구를 놓아 주세요.": "Place the furniture inside the room or yard.",
    "벽과 고정 가구, 출입구는 비워 주세요.": "Keep walls, fixed furniture and doorways clear.",
    "이 버전의 가구 배치 기록을 읽을 수 없어요.": "This version cannot read the saved furniture layout.",
    "가구 배치 목록을 확인해 주세요.": "Check the furniture placement list.",
    "보관함과 가구 배치 기록이 일치하지 않아요.": "The furniture layout and inventory do not match.",
    "다른 가구와 겹쳐요. 빈 칸에 놓아 주세요.": "Another item is in the way. Choose an empty space.",
    "가구 배치 요청을 확인해 주세요.": "Check the furniture placement request.",
    "가구 배치가 바뀌어 최신 상태를 열었어요.": "The layout changed. You’re viewing the latest version.",
    "이 구역에서 쓸 수 있는 가구를 골라 주세요.": "Choose furniture for this area.",
    "가구를 보관함에 넣었어요.": "The furniture was added to storage.",
    "보유한 가구만 옮길 수 있어요.": "You can only move furniture you own.",
    "이미 보관함에 있는 가구예요.": "This furniture is already in storage.",
    "가구를 보관했어요.": "The furniture was put away.",
    "새 배치를 공책에 저장했어요.": "The new layout was saved in your notebook.",
    "홈 요청을 확인해 주세요.": "Check the home request.",
    "방이 바뀌었어요. 확인 후 다시 요청해 주세요.": "The room changed. Check its current layout and try again.",
    "구매할 가구를 확인해 주세요.": "Choose furniture to purchase.",
    "이미 가지고 있는 가구예요.": "You already own this furniture.",
    "코인이 부족해요. 모험에서 코인을 모아 주세요.": "You need more coins. Earn them on adventures.",
    "저장 데이터를 읽을 수 없습니다. 관리자에게 문의해 주세요.": "The saved data could not be read. Contact support.",
    "저장에 실패했습니다. 다시 시도해 주세요.": "The save failed. Try again.",
    "다른 요청을 처리 중입니다. 잠시 후 다시 시도해 주세요.": "Another request is in progress. Try again shortly.",
    "저장소에 접근할 수 없습니다. 관리자에게 문의해 주세요.": "The save folder could not be accessed. Contact support.",
    "저장 데이터의 형식을 확인해 주세요.": "Check the format of the saved data.",
    "세이브 형식이 올바르지 않습니다. 원본을 보존하고 관리자에게 문의해 주세요.": "The save format is invalid. Keep the original file and contact support.",
    "경험치 값이 올바르지 않습니다.": "The XP value is invalid.",
    "접근 설정이 올바르지 않습니다. 관리자에게 문의해 주세요.": "The access settings are invalid. Contact support.",
    "저장 대상을 확인해 주세요.": "Check the save destination.",
    "저장 상태가 바뀌었습니다. 상태를 확인하고 같은 요청을 다시 시도해 주세요.": "The save changed. Check the current state and retry the same request.",
    "세 가지 진화 방향을 확인해 주세요.": "Check the three evolution paths.",
    "진화 설명을 확인해 주세요.": "Check the evolution description.",
    "명령 형식이 올바르지 않습니다.": "The command format is invalid.",
    "지원하지 않는 행동입니다.": "This action is unsupported.",
    "명령 인자가 올바르지 않습니다.": "The command arguments are invalid.",
    "메시지 ID 형식이 올바르지 않습니다.": "The message ID format is invalid.",
    "이 명령에는 추가 인자가 필요하지 않습니다.": "This command takes no additional arguments.",
    "이름은 제어문자 없이 80자 이내로 입력해 주세요.": "Enter a name of up to 80 characters without control characters.",
    "새싹기": "Sprout",
    "성장기": "Growing",
    "성숙기": "Mature",
    "완전체": "Final form",
    "평온": "Content",
    "심심함": "Bored",
    "배고픔": "Hungry",
    "희귀": "Rare",
    "일반": "Common",
    "포유류족": "Mammal",
    "조류족": "Bird",
    "파충류족": "Reptile",
    "기계족": "Machine",
    "요정족": "Fairy",
    "괴수족": "Monster",
    "용족": "Dragon",
    "식물족": "Plant",
    "유령족": "Ghost",
    "불": "Fire",
    "물": "Water",
    "번개": "Thunder",
    "자연": "Nature",
    "바람": "Wind",
    "땅": "Earth",
    "빛": "Light",
    "어둠": "Dark",
    "밥 주기": "Feed",
    "훈련": "Train",
    "hp": "HP",
    "atk": "ATK",
    "def": "DEF",
    "그림 분석": "drawing analysis",
    "대화": "chat",
    "작업": "work",
    "산책": "Walk",
    "길에서 발견한 경험치": "XP on the path",
    "공책에서 처음 만난 모습이에요.": "How your buddy looked when you first met.",
    "함께 알아갈 첫 만남이에요.": "A new place to get to know together.",
    "최근 방문하지 않은 이야기를 만났어요.": "It’s been a while since you visited this story.",
    "최근 함께한 활동이 이 이야기로 이어졌어요.": "Your recent activities led to this story.",
    "버디의 성향이 이 만남으로 이끌었어요.": "Your buddy’s personality led to this meeting.",
    "함께 쌓은 준비를 살릴 수 있어요.": "You can draw on your shared preparation.",
    "천천히 준비해도 괜찮아요.": "You can take your time to prepare.",
}


def text(value):
    return ENGLISH.get(value, value) if language() == 'en' else value


@lru_cache(maxsize=1)
def catalog_lines():
    from buddy_collection import catalog
    ko, en = catalog('ko'), catalog('en')
    lines = {}
    for a, b in zip(ko['items'], en['items']):
        old, new = a['name'], b['name']
        lines['옷장에 추가했어요 · ' + old] = 'Added to wardrobe · ' + new
        lines[old + ' 착용'] = 'Equipped · ' + new
        lines[old + ' 해제'] = 'Unequipped · ' + new
    for arc, entries in ko['stories'].items():
        for a, b in zip(entries['chapters'], en['stories'][arc]['chapters']):
            for old, new in zip(a['labels'], b['labels']):
                lines[old] = new
                lines['지난 준비를 활용해 ' + old] = 'Use your preparations to ' + new[:1].lower() + new[1:]
    return lines


def feedback(value):
    """Render current and older receipts without storing translations or replaying an action."""
    if language() != 'en' or not value:
        return value
    if value in ENGLISH:
        return ENGLISH[value]
    if value in catalog_lines():
        return catalog_lines()[value]
    suffix = ' 다시 보내면 새 AI 요청을 사용해요.'
    if value.endswith(suffix):
        return feedback(value[:-len(suffix)]) + ' Sending again uses a new AI request.'
    suffix = ' 던전으로 가는 입구도 발견했어요!'
    if value.endswith(suffix):
        return feedback(value[:-len(suffix)]) + ' You also discovered a dungeon entrance!'
    if ' · ' in value:
        return ' · '.join(feedback(piece) for piece in value.split(' · '))
    for pattern, template in PATTERNS:
        match = pattern.fullmatch(value)
        if match:
            return template.format(*(ENGLISH.get(part, part) for part in match.groups()))
    return value


PATTERNS = [(re.compile(pattern), template) for pattern, template in (
    (r'쿨타임 (\d+)분 남음', 'Try again in {0} min.'),
    (r'오늘은 더 이상 못 해 \((\d+)회 소진\)', 'You have used all {0} daily turns.'),
    (r'대화 내용을 1~(\d+)자로 입력해 주세요.', 'Enter between 1 and {0} characters.'),
    (r'경험치 (\d+)을 얻었어요.', 'You gained {0} XP.'),
    (r'경험치 \+(\d+)', 'XP +{0}'),
    (r'친밀도 \+(\d+)', 'Bond +{0}'),
    (r'코인 \+(\d+)', 'Coins +{0}'),
    (r'일반 사료 \+(\d+)', 'Food +{0}'),
    (r'맛있는 사료 \+(\d+)', 'Tasty food +{0}'),
    (r'(hp|atk|def) 훈련 완료', '{0} training complete.'),
    (r'(.+?)\((.+?)\) Lv(\d+) 격파!', 'You defeated the level {2} {1} {0}!'),
    (r'(.+?)\((.+?)\)에게 패배\.\.\.', 'The {1} {0} won this battle.'),
    (r'(.+)와 무승부!', 'Your battle with the {0} ended in a draw.'),
    (r'(codex|claude) CLI를 설치하고 로그인해 주세요.', 'Install the {0} CLI and sign in.'),
    (r'(codex|claude) 공식 CLI와 Node.js 설치를 확인해 주세요.', 'Check that Node.js and the official {0} CLI are installed.'),
    (r'(그림 분석|대화|작업) 시간이 초과되었습니다. 자동 재요청은 하지 않았습니다.', 'The {0} request timed out. No automatic retry was made.'),
    (r'(claude|codex) (그림 분석|대화|작업)에 실패했습니다. 로그인 및 사용량을 확인해 주세요.', 'The {0} {1} request failed. Check your sign-in status and usage limits.'),
    (r'(그림 분석|대화|작업) 결과가 너무 큽니다.', 'The {0} result is too large.'),
    (r'CLI의 (그림 분석|대화|작업) 결과를 읽을 수 없습니다. 자동 재요청은 하지 않았습니다.', 'The CLI’s {0} result could not be read. No automatic retry was made.'),
)]
