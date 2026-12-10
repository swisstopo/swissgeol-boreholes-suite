import { FC, useCallback, useContext, useMemo } from "react";
import { useTranslation } from "react-i18next";
import { GridColDef, GridRowId, useGridApiRef } from "@mui/x-data-grid";
import { Photo } from "../../../../api/generated";
import { useApiErrorAlert } from "../../../../hooks/useShowAlertOnError.tsx";
import { formatDate } from "../../../../utils.ts";
import { EditStateContext } from "../../editStateContext.tsx";
import { AttachmentContent } from "../attachmentsContent.tsx";
import { useAttachments } from "../useAttachments.tsx";
import {
  deletePhotos,
  exportPhotos,
  getPhotosByBoreholeId,
  updatePhotos,
  uploadPhoto,
  usePhotos,
  useReloadPhotos,
} from "./photo.ts";
import { comparePhotoDepths } from "./photoDepth.ts";

interface PhotosProps {
  boreholeId: number;
}

export const Photos: FC<PhotosProps> = ({ boreholeId }) => {
  const { t } = useTranslation();
  const { editingEnabled } = useContext(EditStateContext);
  const apiRef = useGridApiRef();
  const showApiErrorAlert = useApiErrorAlert();
  const { data: photos } = usePhotos(boreholeId);
  const reloadPhotos = useReloadPhotos(boreholeId);

  const loadAttachments = useCallback(() => {
    return getPhotosByBoreholeId(boreholeId);
  }, [boreholeId]);

  const addAttachment = async (file?: File) => {
    if (file) {
      await uploadPhoto(boreholeId, file);
    }
  };

  const deleteAttachments = async (ids: number[]) => {
    await deletePhotos(ids);
  };

  const exportAttachments = async (ids: number[]) => {
    await exportPhotos(ids);
  };

  const updateAttachments = useCallback(
    async (updatedRows: Map<GridRowId, Photo>) => {
      const updatedRowsArray = Array.from(updatedRows.entries()).map(([key, value]) => ({
        id: key as number,
        public: value.public ?? false,
      }));
      await updatePhotos(updatedRowsArray);
      try {
        await updatePhotos(updatedRowsArray);
        return true;
      } catch (error) {
        showApiErrorAlert(error);
        return false;
      }
    },
    [showApiErrorAlert],
  );

  const { isLoading, onAdd, onDelete, onExport, getPublicColumnHeader, getPublicColumnCell } = useAttachments({
    apiRef,
    loadAttachments,
    addAttachment,
    deleteAttachments,
    exportAttachments,
    updateAttachments,
    tabStatusToReset: "photos",
    invalidateQueries: reloadPhotos,
  });

  const columns = useMemo<GridColDef<Photo>[]>(
    () => [
      {
        field: "name",
        headerName: t("name"),
        flex: 1,
      },
      {
        field: "created",
        headerName: t("uploaded"),
        resizable: false,
        width: 160,
        renderCell: ({ row }) => formatDate(row.created, true),
      },
      {
        field: "createdBy",
        headerName: t("user"),
        valueGetter: (_value, row) => row.createdBy?.name ?? "-",
        flex: 0.25,
      },
      {
        field: "depth",
        headerName: t("depthMD"),
        resizable: false,
        width: 150,
        valueGetter: (_value, row) => `${row.fromDepth} - ${row.toDepth}`,
        sortComparator: (_value1, _value2, cellParams1, cellParams2) =>
          comparePhotoDepths(
            apiRef.current.getRow<Photo>(cellParams1.id) ?? {},
            apiRef.current.getRow<Photo>(cellParams2.id) ?? {},
          ),
      },
      {
        field: "public",
        headerName: t("public"),
        type: "boolean",
        editable: editingEnabled,
        resizable: false,
        width: editingEnabled ? 150 : 100,
        renderHeader: getPublicColumnHeader,
        renderCell: getPublicColumnCell,
      },
    ],
    [t, apiRef, editingEnabled, getPublicColumnHeader, getPublicColumnCell],
  );

  return (
    <AttachmentContent<Photo>
      apiRef={apiRef}
      isLoading={isLoading}
      columns={columns}
      rows={photos}
      addAttachment={onAdd}
      acceptedFileTypes="image/*"
      requireFileOnAdd
      deleteAttachments={onDelete}
      exportAttachments={onExport}
      addAttachmentButtonLabel="addPhoto"
      noAttachmentsText="noPhotos"
    />
  );
};
