import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { useAuth } from '../context'
import {
  Button,
  FieldError,
  Input,
  Label,
  TextField,
} from '@heroui/react'

export default function SignPage() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')

  const { register } = useAuth()
  const navigate = useNavigate()
  const [submitted, setSubmitted] = useState(false)
  const [pending, setPending] = useState(false)
  const [serverError, setServerError] = useState('')

  const passwordError = !password ? 'Введите пароль'
    : password.length < 8 || password.length > 72 ? 'Пароль должен содержать от 8 до 72 символов'
    : /[\s\p{Script=Cyrillic}]/u.test(password) ? 'Пароль не должен содержать пробелы или кириллицу'
    : !/\p{L}/u.test(password) || !/[0-9]/.test(password) ? 'Добавьте в пароль хотя бы одну букву и одну цифру'
    : ''

  // Проверяем текущие значения полей.
  const errors = {
    email: !email.trim()
      ? 'Введите email'
      : !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())
        ? 'Введите корректный email'
        : '',

    password: passwordError,

    confirmPassword: !confirmPassword
      ? 'Повторите пароль'
      : confirmPassword !== password
        ? 'Пароли не совпадают'
        : '',
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSubmitted(true)
    setServerError('')
    if (Object.values(errors).some(Boolean) || pending) return

    setPending(true)
    try {
      const trimmedEmail = email.trim()
      const result = await register({
        email: trimmedEmail.toLowerCase(),
        password,
        display_name: trimmedEmail.split('@')[0] || 'Пользователь',
      })
      if (result.ok) navigate('/forms', { replace: true })
      else setServerError(result.error ?? 'Не удалось зарегистрироваться.')
    } finally {
      setPending(false)
    }
  }

  return (
    <section className="mx-auto w-full max-w-sm py-8">
      <h1 className="mb-2 text-2xl font-semibold">
        Регистрация
      </h1>

      <p className="mb-6 text-sm">
        Введите email и придумайте пароль.
      </p>

      <form
        onSubmit={handleSubmit}
        noValidate
        className="flex flex-col gap-4"
      >
        <TextField
          value={email}
          onChange={setEmail}
          isRequired
          validationBehavior="aria"
          isInvalid={submitted && Boolean(errors.email)}
        >
          <Label>Email</Label>
          <Input
            name="email"
            type="email"
            autoComplete="email"
            placeholder="you@example.com"
          />
          <FieldError>{errors.email}</FieldError>
        </TextField>

        <TextField
          value={password}
          onChange={setPassword}
          isRequired
          validationBehavior="aria"
          isInvalid={submitted && Boolean(errors.password)}
        >
          <Label>Пароль</Label>
          <Input
            name="password"
            type="password"
            autoComplete="new-password"
            placeholder="Минимум 8 символов"
          />
          <FieldError>{errors.password}</FieldError>
        </TextField>

        <TextField
          value={confirmPassword}
          onChange={setConfirmPassword}
          isRequired
          validationBehavior="aria"
          isInvalid={submitted && Boolean(errors.confirmPassword)}
        >
          <Label>Повторите пароль</Label>
          <Input
            name="confirmPassword"
            type="password"
            autoComplete="new-password"
            placeholder="Введите пароль ещё раз"
          />
          <FieldError>{errors.confirmPassword}</FieldError>
        </TextField>

        {serverError && <p role="alert" className="text-sm text-danger">{serverError}</p>}

        <Button type="submit" className="w-full" isDisabled={pending}>
          {pending ? 'Регистрируем…' : 'Зарегистрироваться'}
        </Button>
      </form>

      <p className="mt-5 text-sm">
        Уже есть аккаунт?{' '}
        <Link to="/login" className="underline">
          Войти
        </Link>
      </p>

    </section>
  )
}
