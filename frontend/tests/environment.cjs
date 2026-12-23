const { TestEnvironment } = require('jest-environment-jsdom');

// React Router builds Fetch API objects on navigation, and jsdom has none. Use Node's own,
// with Node's AbortController so that its signals are accepted by Request.
module.exports = class extends TestEnvironment {
  constructor(...args) {
    super(...args);
    Object.assign(this.global, {
      Request,
      Response,
      Headers,
      AbortController,
      AbortSignal,
      TextEncoder,
      TextDecoder,
      crypto,
    });
  }
};
