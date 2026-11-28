module.exports = {
  preset: 'jest-expo',
  setupFilesAfterEnv: ['<rootDir>/jest.setup.ts'],
  moduleDirectories: ['node_modules', '<rootDir>/node_modules'],
  modulePaths: ['<rootDir>/node_modules'],
  moduleNameMapper: {
    '^@/(.*)$': '<rootDir>/src/$1',
    '^@dojomaster/shared$': '<rootDir>/../packages/shared/src/index.ts',
    '^@dojomaster/shared/types$': '<rootDir>/../packages/shared/src/types.ts',
    '^@dojomaster/shared/client$': '<rootDir>/../packages/shared/src/client.ts',
    '^@dojomaster/shared/queryKeys$': '<rootDir>/../packages/shared/src/queryKeys.ts',
    '^@dojomaster/shared/i18n$': '<rootDir>/../packages/shared/src/i18n/index.ts',
    '^@dojomaster/shared/formatters$': '<rootDir>/../packages/shared/src/formatters.ts',
  },
  transformIgnorePatterns: [
    'node_modules/(?!((jest-)?react-native|@react-native(-community)?)|expo(nent)?|@expo(nent)?/.*|@expo-google-fonts/.*|react-navigation|@react-navigation/.*|@sentry/react-native|native-base|react-native-svg|react-native-paper|react-native-safe-area-context|react-native-screens)',
  ],
};
