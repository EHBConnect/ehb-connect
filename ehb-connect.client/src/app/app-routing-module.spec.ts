import { routes } from './app-routing-module';
import { authGuard } from './guards/auth.guard';

describe('application route protection', () => {
  it('keeps welcome, login and register public', () => {
    for (const path of ['welcome', 'login', 'register']) {
      const route = routes.find(candidate => candidate.path === path);
      expect(route).toBeDefined();
      expect(route?.canActivate).toBeUndefined();
      expect(route?.canActivateChild).toBeUndefined();
    }
  });

  it('places every existing private page in the guarded route group', () => {
    const group = routes.find(route => route.canActivateChild?.includes(authGuard));
    expect(group).toBeDefined();
    for (const path of ['overview', 'find-projects', 'skill-exchange', 'project-matches', 'messages', 'profile']) {
      expect(group?.children?.some(child => child.path === path)).toBeTrue();
      expect(routes.some(route => route.path === path)).toBeFalse();
    }
  });

  it('does not allow unguarded new top-level component routes', () => {
    const publicPaths = ['welcome', 'login', 'register'];
    expect(routes.filter(route => route.component && !publicPaths.includes(route.path ?? ''))).toEqual([]);
  });
});
