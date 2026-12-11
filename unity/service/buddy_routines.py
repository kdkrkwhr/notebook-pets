"""Localized offline story and routine views over committed engine outcomes."""
import personality
from buddy_collection import catalog
from buddy_locale import ENGLISH, language, text


ACTION_NAMES = {'feed': '밥 주기', 'snack': '간식', 'play': '놀아주기', 'sleep': '휴식',
                'train': '훈련', 'walk': '산책'}
SELECTION = {'first': '함께 알아갈 첫 만남이에요.', 'variety': '최근 방문하지 않은 이야기를 만났어요.',
             'experience': '최근 함께한 활동이 이 이야기로 이어졌어요.',
             'personality': '버디의 성향이 이 만남으로 이끌었어요.'}


def influence(story, locale):
    reasons = []
    english = locale == 'en'
    en_actions = {'feed': 'feeding', 'snack': 'treats', 'play': 'playtime', 'sleep': 'rest',
                  'train': 'training', 'walk': 'walks'}
    if story['chapter'] == 0 and story.get('selection') in SELECTION:
        reason = SELECTION[story['selection']]
        reasons.append(ENGLISH[reason] if english else reason)
    evidence = story.get('evidence')
    if evidence:
        if english:
            if story['prepared']:
                actions = ' and '.join(en_actions[k] for k in evidence['actions'])
                support = ' and your earlier safe choice' if evidence['support_used'] else ''
                reasons.append(f'Your {actions}{support} prepared you for this challenge.')
            else:
                missing = ' and '.join(en_actions[k] for k in evidence['missing'])
                reasons.append(f'More {missing} would help you make the most of the bold choice.')
        elif story['prepared']:
            actions = ' · '.join(ACTION_NAMES[k] for k in evidence['actions'])
            support = '과 지난번의 안전한 선택' if evidence['support_used'] else ''
            reasons.append(f'{actions} 경험{support} 덕분에 이번 도전을 해낼 준비가 됐어요.')
        else:
            missing = ' · '.join(ACTION_NAMES[k] for k in evidence['missing'])
            reasons.append(f'{missing} 경험이 더 쌓이면 적극적인 선택에서 더 큰 성과를 낼 수 있어요.')
    else:
        reason = '함께 쌓은 준비를 살릴 수 있어요.' if story['prepared'] else '천천히 준비해도 괜찮아요.'
        reasons.append(ENGLISH[reason] if english else reason)
    return ' '.join(reasons)


def story_view(story, locale=None):
    locale = locale or language()
    english = locale == 'en'
    arc = catalog(locale)['stories'][story['arc']]
    chapter = arc['chapters'][story['chapter']]
    setting = arc['settings'][story['variant']] if 'variant' in story else ''
    first, second = chapter['labels']
    previous = ''
    if story['previous_choice'] == 1:
        previous = 'You build on your preparations from last time. ' if english else '지난번 차근차근 마련한 준비를 이어 가요. '
        first = 'Use your preparations to ' + first[:1].lower() + first[1:] if english else '지난 준비를 활용해 ' + first
    elif story['previous_choice'] == 0:
        previous = 'You continue what you explored last time. ' if english else '지난번 직접 살펴본 일을 이어 가요. '
    result = dict(choiceId=story['choice_id'], arc=story['arc'], chapter=story['chapter'] + 1,
                  title=chapter['title'], description=previous + chapter['scene'], setting=setting,
                  firstLabel=first, secondLabel=second, influence=influence(story, locale))
    if story['state'] == 'done':
        safe = story['choice'] == 1
        ending = chapter['endings'][2 if safe else 0 if story['prepared'] else 1]
        if english:
            ending += ' Your shared story becomes a memory.' if story['chapter'] == 2 else ' This choice continues on a later walk.'
        else:
            ending += ' 함께한 이야기가 추억으로 남았어요.' if story['chapter'] == 2 else ' 다음 산책에서 이 선택이 이어져요.'
        result.update(chosenLabel=second if safe else first, ending=ending, coins=story['coins'],
                      bond=story['intimacy'], xp=story.get('xp', 0),
                      traitDelta=story.get('trait_delta', dict.fromkeys(personality.AXES, 0)))
    return result


def view(core, status, rules):
    quest = status['quest']
    attendance, reward = rules['commands']['attendance'], quest['reward']
    daily = dict(date=quest['date'], attended=status['attended'], attendanceXp=attendance['xp'],
                 attendanceFeed=attendance['normal_feed'], claimed=quest['claimed'], ready=quest['ready'],
                 questXp=reward['xp'], questRareFeed=reward['rare_feed'], questCoins=reward['coins'],
                 tasks=[dict(task, label=text(task['label'])) for task in quest['tasks']])
    energy = status['walk_energy']
    charges = dict(charges=energy['charges'], capacity=energy['capacity'],
                   nextInSeconds=energy['next_in_seconds'], rechargeSeconds=energy['recharge_seconds'])
    story = status['journey']
    previous = story if story and story['state'] == 'done' else core.get('unity_last_story')
    return dict(daily=daily, energy=charges, lastStory=story_view(previous) if previous else dict(choiceId=''),
                personality=personality.expression(core)['values'])
