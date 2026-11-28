import React from 'react';
import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { I18nProvider } from '@/lib/i18n';
import { StudentAvatar } from './StudentAvatar';

function renderWithProviders(ui: React.ReactElement) {
  return render(<I18nProvider>{ui}</I18nProvider>);
}

describe('StudentAvatar', () => {
  it('renders an img element when a custom avatarUrl is provided', () => {
    renderWithProviders(
      <StudentAvatar
        avatarUrl="https://cdn.example.com/alunos/joao.png"
        avatarKey="avatar-adult-m"
        name="João Silva"
      />
    );

    const img = screen.getByRole('img', { name: 'João Silva' });
    expect(img.tagName).toBe('IMG');
    expect(img).toHaveAttribute('src', 'https://cdn.example.com/alunos/joao.png');
  });

  it('renders distinct accessible inline SVG avatars for preset keys', () => {
    const { rerender } = renderWithProviders(
      <StudentAvatar avatarKey="avatar-kids-m" name="Lucas" />
    );

    const kidsSvg = screen.getByRole('img', { name: /Lucas.*infantil masculino/i });
    expect(kidsSvg.tagName.toLowerCase()).toBe('svg');
    expect(kidsSvg).toHaveAttribute('data-avatar-key', 'avatar-kids-m');
    const kidsMarkup = kidsSvg.outerHTML;

    rerender(
      <I18nProvider>
        <StudentAvatar avatarKey="avatar-adult-f" name="Mariana" />
      </I18nProvider>
    );

    const adultFemaleSvg = screen.getByRole('img', { name: /Mariana.*adulto feminino/i });
    expect(adultFemaleSvg.tagName.toLowerCase()).toBe('svg');
    expect(adultFemaleSvg).toHaveAttribute('data-avatar-key', 'avatar-adult-f');
    const adultFemaleMarkup = adultFemaleSvg.outerHTML;

    rerender(
      <I18nProvider>
        <StudentAvatar avatarKey="avatar-anonymized" />
      </I18nProvider>
    );

    const anonymizedSvg = screen.getByRole('img', { name: /anonimizado/i });
    expect(anonymizedSvg.tagName.toLowerCase()).toBe('svg');
    expect(anonymizedSvg).toHaveAttribute('data-avatar-key', 'avatar-anonymized');
    const anonymizedMarkup = anonymizedSvg.outerHTML;

    expect(kidsMarkup).not.toBe(adultFemaleMarkup);
    expect(adultFemaleMarkup).not.toBe(anonymizedMarkup);
    expect(kidsMarkup).not.toBe(anonymizedMarkup);
  });
});
