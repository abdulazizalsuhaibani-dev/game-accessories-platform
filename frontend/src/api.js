// Single home for the deployed API origin. Same value the components used
// inline before the redesign — collected here so new screens don't add more
// copies of it.
//
// REACT_APP_API_BASE overrides it for one build (Create React App inlines it at build
// time). It has to include /api/v1 and no trailing slash.
export const API_BASE =
  process.env.REACT_APP_API_BASE || "https://game-accessories-api.onrender.com/api/v1";

export function authHeaders() {
  const token = localStorage.getItem("token");
  return { Authorization: `Bearer ${token}` };
}
