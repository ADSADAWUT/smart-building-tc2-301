import { useState } from 'react';
import Login from './Login.jsx';
import Dashboard from './Dashboard.jsx';

export default function App() {
  const [currentUser, setCurrentUser] = useState(null);
  const [dbMode, setDbMode] = useState('');

  function handleLoginSuccess({ user, dbMode: mode }) {
    setDbMode(mode || '');
    setCurrentUser(user);
  }

  function handleLogout() {
    setCurrentUser(null);
  }

  if (currentUser) {
    return (
      <Dashboard
        currentUser={currentUser}
        dbMode={dbMode}
        onLogout={handleLogout}
      />
    );
  }

  return <Login onLoginSuccess={handleLoginSuccess} />;
}
