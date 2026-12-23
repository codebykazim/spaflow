module.exports = {
  testEnvironment: '<rootDir>/tests/environment.cjs',
  setupFilesAfterEnv: ['<rootDir>/tests/setup.js'],
  moduleNameMapper: { '\\.css$': '<rootDir>/tests/styleStub.cjs' },
};
