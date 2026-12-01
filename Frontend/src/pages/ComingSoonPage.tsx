import { Link } from 'react-router-dom'
import { PageHeader, Panel } from '../components/ui/PageHeader'
import { EmptyState } from '../components/ui/DataState'

interface ComingSoonPageProps {
  title: string
}

/** Placeholder for modules scheduled for a later task; it offers no non-working actions. */
function ComingSoonPage({ title }: ComingSoonPageProps) {
  return (
    <>
      <PageHeader title={title} />
      <Panel>
        <EmptyState
          title="Chức năng đang được hoàn thiện"
          description="Màn hình này sẽ có trong bản cập nhật tiếp theo."
          action={
            <Link
              to="/dashboard"
              className="text-sm font-semibold text-emerald-700 transition-colors hover:text-emerald-800"
            >
              Về trang tổng quan
            </Link>
          }
        />
      </Panel>
    </>
  )
}

export default ComingSoonPage
