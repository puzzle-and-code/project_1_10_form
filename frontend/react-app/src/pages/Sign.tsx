import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { isAxiosError } from 'axios'
import { refreshClient } from '../api/httpClient'
import {
  Button,
  FieldError,
  Input,
  Label,
  Modal,
  TextField,
} from '@heroui/react'

export default function SignPage() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')

  const navigate = useNavigate()
  const [submitted, setSubmitted] = useState(false)
  const [isSuccessOpen, setIsSuccessOpen] = useState(false)
  const [pending, setPending] = useState(false)
  const [serverError, setServerError] = useState('')

  // Проверяем текущие значения полей.
  const errors = {
    email: !email.trim()
      ? 'Введите email'
      : !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())
        ? 'Введите корректный email'
        : '',

    password: !password
      ? 'Введите пароль'
      : password.length < 8
        ? 'Пароль должен содержать минимум 8 символов'
        : '',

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
      await refreshClient.post('/auth/register', {
        email: trimmedEmail,
        password,
        display_name: trimmedEmail.split('@')[0] || 'Пользователь',
      })
      setIsSuccessOpen(true)
    } catch (error) {
      const data = isAxiosError(error) ? error.response?.data : null
      const fieldErrors = data?.errors && typeof data.errors === 'object'
        ? Object.values(data.errors).flat().filter((item: unknown) => typeof item === 'string')
        : []
      setServerError(data?.message || fieldErrors[0] || 'Не удалось зарегистрироваться. Проверьте данные и попробуйте снова.')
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

      <Modal.Backdrop
        isOpen={isSuccessOpen}
        onOpenChange={setIsSuccessOpen}
      >
        <Modal.Container size="sm" placement="center">
          <Modal.Dialog>
            <Modal.CloseTrigger aria-label="Закрыть окно" />
            <Modal.Header>
              <Modal.Heading>Вы зарегистрировались</Modal.Heading>
            </Modal.Header>
            <Modal.Footer>
              <Button
                type="button"
                autoFocus
                onPress={() => navigate('/login')}
              >
                Войти
              </Button>
            </Modal.Footer>
          </Modal.Dialog>
        </Modal.Container>
      </Modal.Backdrop>
    </section>
  )
}
