import { describe, expect, it } from 'vitest';
import { translate, translateApiError } from './index';

describe('i18n', () => {
  it('translates nested keys from pt-BR dictionary', () => {
    expect(translate('common.appName')).toBe('DojoMaster');
    expect(translate('auth.submit')).toBe('Entrar');
    expect(translate('nonexistent.key')).toBe('nonexistent.key');
  });

  it('translates known backend API error codes to pt-BR messages', () => {
    expect(translateApiError('INVALID_CREDENTIALS')).toBe(
      'E-mail/CPF ou senha inválidos.'
    );
    expect(translateApiError('MINOR_GUARDIAN_REQUIRED')).toBe(
      'Alunos menores de 18 anos precisam de um responsável legal cadastrado.'
    );
  });

  it('falls back to provided message or generic unknown error for unmapped error codes', () => {
    expect(
      translateApiError('UNMAPPED_CUSTOM_CODE', 'Mensagem específica do servidor')
    ).toBe('Mensagem específica do servidor');

    expect(translateApiError('UNMAPPED_CUSTOM_CODE')).toBe(
      'Ocorreu um erro inesperado. Tente novamente.'
    );
  });
});
