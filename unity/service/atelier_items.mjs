// Windows accessories use fitted Unity meshes. Keep each set in guardian award order.
function region(id, rows) {
  return rows.map(([key, slot, en, ko, detailEn, detailKo], index) => ({
    id: key, region: id, slot, name: [en, ko], description: [detailEn, detailKo],
    rarity: index === 3 ? 'rare' : 'standard',
    reward: index === 3 ? 'milestone' : 'regional',
  }));
}

export const atelierItems = [
  ...region('forestruins', [
    ['acorn-cap', 'head', 'Acorn Cap', '도토리 탐험모',
      'An oak leaf points the way from the brim of a little acorn cap.',
      '도토리 깍정이에 꽂힌 참나무 잎이 숲길을 가리켜요.'],
    ['sundial-pendant', 'neck', 'Sundial Pendant', '해시계 목걸이',
      'A tiny brass fin casts a shadow across the old stone dial.',
      '햇빛이 들면 작은 황동 조각이 돌판에 그림자를 드리워요.'],
    ['ivy-orbit', 'aura', 'Ivy Orbit', '맴도는 담쟁이',
      'Pairs of ivy leaves trail behind your buddy in a slow circle.',
      '유적을 타고 오르던 담쟁이 잎이 두 장씩 짝지어 맴돌아요.'],
    ['owl-mantle', 'back', 'Owl Mantle', '돌부엉이 망토',
      'Two watchful eyes peek out from rows of soft, mossy feathers.',
      '이끼 빛깔 깃털 사이에서 부엉이 눈무늬가 빼꼼 내다봐요.'],
  ]),
  ...region('abandonedlab', [
    ['ion-orbit', 'aura', 'Ion Orbit', '이온 궤도',
      'Blue ions glide along a tilted ring from the lab’s last experiment.',
      '마지막 실험에서 남은 푸른 입자가 기울어진 고리를 따라 흘러요.'],
    ['sample-vial', 'neck', 'Sample Vial', '표본병 목걸이',
      'A glass vial holds a drop of turquoise light under a metal cap.',
      '금속 마개 아래로 청록빛 한 방울이 찰랑이는 표본병이에요.'],
    ['circuit-coat', 'back', 'Circuit Coat', '회로 가운',
      'Fine traces branch across the two white tails of a lab coat.',
      '하얀 가운의 두 자락 위로 가느다란 회로가 갈라져요.'],
    ['prism-goggles', 'head', 'Prism Goggles', '프리즘 고글',
      'Twin lenses split the lab lights into violet and turquoise.',
      '관측실의 조명이 두 렌즈에서 보랏빛과 청록빛으로 갈라져요.'],
  ]),
  ...region('dragonnest', [
    ['starwing-mantle', 'back', 'Starwing Mantle', '별날개 망토',
      'Golden ribs hold open a pair of wings the color of the midnight sky.',
      '한밤의 하늘을 닮은 날개 한 쌍이 금빛 뼈대를 따라 펼쳐져요.'],
    ['moon-egg-locket', 'neck', 'Moon Egg Locket', '달빛 용알 목걸이',
      'A silver crescent cradles a tiny replica of a dragon egg.',
      '은빛 초승달이 조그만 용의 알 모형을 품고 있어요.'],
    ['comet-orbit', 'aura', 'Comet Orbit', '혜성 무리',
      'Little comets draw curved tails of starlight around your buddy.',
      '작은 혜성들이 버디 곁에 둥글게 휘어진 별빛 꼬리를 그려요.'],
    ['astral-diadem', 'head', 'Astral Diadem', '고룡의 별관',
      'The nest’s guiding star rests between two swept golden horns.',
      '둥지의 길잡이별이 뒤로 휘어진 황금 뿔 사이에 내려앉았어요.'],
  ]),
];
