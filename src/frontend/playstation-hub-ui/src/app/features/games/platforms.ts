import { GamePlatform } from '../../core/api/api.models';

export const platformOptions: { value: GamePlatform; label: string }[] = [
  { value: 'ps5', label: 'PS5' },
  { value: 'ps4', label: 'PS4' },
  { value: 'ps3', label: 'PS3' },
  { value: 'psVita', label: 'PS Vita' },
  { value: 'pc', label: 'PC' },
  { value: 'other', label: 'Outra' },
];

export const platformLabel = (platform: GamePlatform): string =>
  platformOptions.find((option) => option.value === platform)?.label ?? platform;
