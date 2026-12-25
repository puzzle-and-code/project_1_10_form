import { useState } from 'react';
import { getLoginError, MIN_PASSWORD_LENGTH } from '../../api/auth';
import { useAuth } from '../../context';

interface FieldErrors {
  login?: string;
  password?: string;
}

interface Touched {
  login: boolean;
  password: boolean;
}

function validate(login: string, password: string): FieldErrors {
  const errors: FieldErrors = {};
  const loginError = getLoginError(login);

  if (loginError) {
    errors.login = loginError;
  }

  if (!password) {
    errors.password = 'Пароль обязателен';
  } else if (password.length < MIN_PASSWORD_LENGTH) {
    errors.password = `Пароль должен содержать минимум ${MIN_PASSWORD_LENGTH} символов`;
  }

  return errors;
}

export function useLoginForm() {
  const { login: signIn } = useAuth();
  const [login, setLogin] = useState('');
  const [password, setPassword] = useState('');

  // touched — показываем ошибку только после первого касания поля
  const [touched, setTouched] = useState<Touched>({ login: false, password: false });

  const [isLoading, setIsLoading] = useState(false);
  const [serverError, setServerError] = useState<string | null>(null);
  const [isSuccess, setIsSuccess] = useState(false);

  const fieldErrors = validate(login, password);
  const isFormValid = Object.keys(fieldErrors).length === 0;

  function handleBlur(field: keyof Touched) {
    setTouched((prev) => ({ ...prev, [field]: true }));
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();

    // Показываем все ошибки при попытке сабмита
    setTouched({ login: true, password: true });
    if (!isFormValid) return;

    setIsLoading(true);
    setServerError(null);

    try {
      const result = await signIn({ login, password });

      if (result.ok) {
        setIsSuccess(true);
      } else {
        setServerError(result.error ?? 'Произошла ошибка при входе');
      }
    } catch {
      setServerError('Не удалось выполнить вход. Попробуйте ещё раз.');
    } finally {
      setIsLoading(false);
    }
  }

  return {
    login,
    password,
    touched,
    fieldErrors,
    isFormValid,
    isLoading,
    serverError,
    isSuccess,
    setLogin,
    setPassword,
    handleBlur,
    handleSubmit,
  };
}
