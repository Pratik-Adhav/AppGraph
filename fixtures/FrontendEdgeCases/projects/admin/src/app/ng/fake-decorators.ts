// A home-made decorator that happens to be called Component: not Angular's.
export function Component(_metadata: object) {
  return <T>(target: T) => target;
}
